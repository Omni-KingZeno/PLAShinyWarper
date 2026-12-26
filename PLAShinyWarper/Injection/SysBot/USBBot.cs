using System;
using System.Collections.Generic;
using System.Threading;
using LibUsbDotNet;
using LibUsbDotNet.Main;

namespace NHSE.Injection
{
    public class USBBot : IRAMReadWriter
    {
        private UsbDevice? SwDevice;
        private UsbEndpointReader? reader;
        private UsbEndpointWriter? writer;

        public bool Connected { get; private set; }
        public int? Port { get; private set; }
        public int MaximumTransferSize { get { return 468; } }

        private readonly object _sync = new object();

        public bool Connect(int? port = null)
        {
            lock (_sync)
            {
                SwDevice = null;
                Port = null;
                var detectedPorts = new List<string>();

                foreach (UsbRegistry ur in UsbDevice.AllDevices)
                {
                    if (ur.Vid != 1406 || ur.Pid != 12288)
                        continue;

                    ur.DeviceProperties.TryGetValue("Address", out var addr);
                    string? addrStr = addr?.ToString();
                    if (!string.IsNullOrWhiteSpace(addrStr))
                        detectedPorts.Add(addrStr);

                    if (port.HasValue && port.Value > 0)
                    {
                        if (addrStr == port.Value.ToString())
                        {
                            SwDevice = ur.Device;
                            Port = port.Value;
                            break;
                        }
                    }
                    else
                    {
                        SwDevice = ur.Device;
                        if (int.TryParse(addrStr, out int parsedPort))
                            Port = parsedPort;
                        break;
                    }
                }

                if (SwDevice == null)
                {
                    if (port.HasValue && port.Value > 0 && detectedPorts.Count > 0)
                        throw new Exception($"USB device on port {port.Value} not found. Detected port(s): {string.Join(", ", detectedPorts)}.");
                    throw new Exception("Device Not Found.");
                }

                if (SwDevice.IsOpen)
                    SwDevice.Close();
                SwDevice.Open();

                if (SwDevice is IUsbDevice wholeUsbDevice)
                {
                    // This is a "whole" USB device. Before it can be used, 
                    // the desired configuration and interface must be selected.

                    // Select config #1
                    wholeUsbDevice.SetConfiguration(1);

                    // Claim interface #0.
                    bool resagain = wholeUsbDevice.ClaimInterface(0);
                    if (!resagain)
                    {
                        wholeUsbDevice.ReleaseInterface(0);
                        wholeUsbDevice.ClaimInterface(0);
                    }
                }
                else
                {
                    Disconnect();
                    throw new Exception("Device is using WinUSB driver. Use libusbK and create a filter");
                }

                // open read write endpoints 1.
                reader = SwDevice.OpenEndpointReader(ReadEndpointID.Ep01);
                writer = SwDevice.OpenEndpointWriter(WriteEndpointID.Ep01);

                Connected = true;
                return true;
            }
        }

        public void Disconnect()
        {
            lock (_sync)
            {
                if (SwDevice != null)
                {
                    if (SwDevice.IsOpen)
                    {
                        if (SwDevice is IUsbDevice wholeUsbDevice)
                            wholeUsbDevice.ReleaseInterface(0);
                        SwDevice.Close();
                    }
                }

                reader?.Dispose();
                writer?.Dispose();
                Port = null;
                Connected = false;
            }
        }

        private int ReadInternal(byte[] buffer)
        {
            if (reader == null)
                throw new Exception("USB reader is null, you may have disconnected the device during previous function");

            byte[] sizeOfReturn = new byte[4];
            int headerRead = 0;
            while (headerRead < sizeOfReturn.Length)
            {
                var ecHeader = reader.Read(sizeOfReturn, headerRead, sizeOfReturn.Length - headerRead, 5000, out int hdrLen);
                if (ecHeader != ErrorCode.None)
                {
                    Disconnect();
                    throw new Exception(UsbDevice.LastErrorString);
                }
                if (hdrLen == 0)
                {
                    Disconnect();
                    throw new Exception("USB read returned 0 bytes while reading response size header.");
                }
                headerRead += hdrLen;
            }

            int size = BitConverter.ToInt32(sizeOfReturn, 0);
            if (size <= 0)
                return 0;

            byte[] recvBuf = size == buffer.Length ? buffer : new byte[size];
            int transfSize = 0;
            while (transfSize < size)
            {
                Thread.Sleep(1);
                var ec = reader.Read(recvBuf, transfSize, Math.Min(reader.ReadBufferSize, size - transfSize), 5000, out int lenVal);
                if (ec != ErrorCode.None)
                {
                    Disconnect();
                    throw new Exception(UsbDevice.LastErrorString);
                }
                if (lenVal == 0)
                {
                    Disconnect();
                    throw new Exception($"USB bulk read stalled at {transfSize}/{size} bytes.");
                }
                transfSize += lenVal;
            }

            if (!ReferenceEquals(recvBuf, buffer))
                Buffer.BlockCopy(recvBuf, 0, buffer, 0, Math.Min(size, buffer.Length));

            return Math.Min(size, buffer.Length);
        }

        private int SendInternal(byte[] buffer)
        {
            if (writer == null)
                throw new Exception("USB writer is null, you may have disconnected the device during previous function");

            uint pack = (uint)buffer.Length + 2;
            var ec = writer.Write(BitConverter.GetBytes(pack), 2000, out _);
            if (ec != ErrorCode.None)
            {
                Disconnect();
                throw new Exception(UsbDevice.LastErrorString);
            }
            ec = writer.Write(buffer, 2000, out var l);
            if (ec != ErrorCode.None)
            {
                Disconnect();
                throw new Exception(UsbDevice.LastErrorString);
            }
            return l;
        }

        public int Read(byte[] buffer)
        {
            lock (_sync)
            {
                return ReadInternal(buffer);
            }
        }

        public byte[] ReadBytes(ulong offset, int length, RWMethod method = RWMethod.Heap)
        {
            if (length > MaximumTransferSize)
                return ReadBytesLarge(offset, length, method);
            lock (_sync)
            {
                var cmd = SwitchCommandMethodHelper.GetPeekCommand(offset, length, method, true);
                SendInternal(cmd);

                // give it time to push data back
                Thread.Sleep((length / 256));

                var buffer = new byte[length];
                var _ = ReadInternal(buffer);
                //return Decoder.ConvertHexByteStringToBytes(buffer);
                return buffer;
            }
        }

        public void WriteBytes(byte[] data, ulong offset, RWMethod method = RWMethod.Heap)
        {
            if (data.Length > MaximumTransferSize)
                WriteBytesLarge(data, offset, method);
            else
                lock (_sync)
                {
                    SendInternal(SwitchCommandMethodHelper.GetPokeCommand(offset, data, method, true));

                    // give it time to push data back
                    Thread.Sleep((data.Length / 256));
                }
        }

        public void SendBytes(byte[] encodeData)
        {
            lock (_sync)
            {
                SendInternal(encodeData);
            }
        }

        public byte[] GetVersion()
        {
            lock (_sync)
            {
                var cmd = SwitchCommand.Version();
                SendInternal(cmd);

                // give it time to push data back
                Thread.Sleep(1);
                var buffer = new byte[9];
                var _ = ReadInternal(buffer);
                return buffer;
            }
        }

        public void Configure(string name, string value)
        {
            lock (_sync)
            {
                SendInternal(SwitchCommand.Configure(name, value));

                // give it time to push data back
                Thread.Sleep(1);
            }
        }

        private void WriteBytesLarge(byte[] data, ulong offset, RWMethod method)
        {
            int byteCount = data.Length;
            for (int i = 0; i < byteCount; i += MaximumTransferSize)
                WriteBytes(SubArray(data, i, MaximumTransferSize), offset + (ulong)i, method);
        }

        private byte[] ReadBytesLarge(ulong offset, int length, RWMethod method)
        {
            List<byte> read = new List<byte>();
            for (int i = 0; i < length; i += MaximumTransferSize)
                read.AddRange(ReadBytes(offset + (ulong)i, Math.Min(MaximumTransferSize, length - i), method));
            return read.ToArray();
        }

        private static T[] SubArray<T>(T[] data, int index, int length)
        {
            if (index + length > data.Length)
                length = data.Length - index;
            T[] result = new T[length];
            Array.Copy(data, index, result, 0, length);
            return result;
        }

        public ulong FollowMainPointer(long[] jumps)
        {
            if (jumps.Length == 0)
                return 0;
            var mainBytes = ReadBytes((ulong)jumps[0], 8, RWMethod.Main);
            if (mainBytes.Length < 8)
                return 0;
            ulong addr = BitConverter.ToUInt64(mainBytes, 0);
            if (addr == 0)
                return 0;
            for (int i = 1; i < jumps.Length; i++)
            {
                addr = (ulong)((long)addr + jumps[i]);
                var nextBytes = ReadBytes(addr, 8, RWMethod.Absolute);
                if (nextBytes.Length < 8)
                    return 0;
                addr = BitConverter.ToUInt64(nextBytes, 0);
                if (addr == 0)
                    return 0;
            }
            return addr;
        }

        public ulong GetMainNsoBase()
        {
            lock (_sync)
            {
                SendInternal(SwitchCommand.GetMainNsoBase(false));
                Thread.Sleep(1);
                var buffer = new byte[8];
                var read = ReadInternal(buffer);
                if (read < 8)
                    return 0;
                return BitConverter.ToUInt64(buffer, 0);
            }
        }

        public byte[] PeekMainPointer(long[] jumps, int length)
        {
            ulong addr = FollowMainPointer(jumps);
            return addr == 0 ? Array.Empty<byte>() : ReadBytes(addr, length, RWMethod.Absolute);
        }

        void IRAMReadWriter.SendBytes(byte[] encodeData) => SendBytes(encodeData);

        byte[] IRAMReadWriter.GetVersion() => GetVersion();

        byte[] IRAMReadWriter.GetBattery() => throw new NotSupportedException("Battery query is not supported over USB.");

        ulong IRAMReadWriter.FollowMainPointer(long[] jumps) => FollowMainPointer(jumps);

        byte[] IRAMReadWriter.PeekMainPointer(long[] jumps, int length) => PeekMainPointer(jumps, length);

        void IRAMReadWriter.FreezeBytes(byte[] data, uint offset)
        {
            throw new NotImplementedException();
        }

        void IRAMReadWriter.UnFreezeBytes(uint offset)
        {
            throw new NotImplementedException();
        }

        byte IRAMReadWriter.GetFreezeCount()
        {
            throw new NotImplementedException();
        }

        void IRAMReadWriter.UnfreezeAll()
        {
            throw new NotImplementedException();
        }

        void IRAMReadWriter.FreezePause()
        {
            throw new NotImplementedException();
        }

        void IRAMReadWriter.FreezeUnpause()
        {
            throw new NotImplementedException();
        }
    }
}
