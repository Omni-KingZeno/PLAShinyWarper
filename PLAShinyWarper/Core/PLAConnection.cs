using System.Buffers.Binary;
using NHSE.Injection;
using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public sealed class PLAConnection
{
    private readonly SysBot _wifi = new();
    private readonly USBBot _usb = new();
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    private ulong _cachedMainBase;
    private ulong _cachedLandmarkBlockAddr;
    public void ClearLandmarkCache() => _cachedLandmarkBlockAddr = 0;
    public bool IsConnected => _usb.Connected || _wifi.Connected;
    public bool IsUsb => _usb.Connected;
    public bool HasSyncedTrainer { get; private set; }
    public bool HasShinyCharm { get; private set; }
    public int PerfectDexCount { get; private set; }
    public int CompleteDexCount { get; private set; }
    public string ConnectionLabel => _usb.Connected
        ? (_usb.Port is int p && p > 0 ? $"USB (Port {p})" : "USB")
        : _wifi.Connected ? $"Wi-Fi ({_wifi.IP})" : "Disconnected";

    private IRAMReadWriter ActiveRW => _usb.Connected ? _usb : _wifi;

    public async Task ConnectWifiAsync(string ip, int port = 6000)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                if (_usb.Connected) _usb.Disconnect();
                if (_wifi.Connected) _wifi.Disconnect();
                _wifi.Connect(ip.Trim(), port);
                _cachedMainBase = 0;
                _cachedLandmarkBlockAddr = 0;
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task ConnectUsbAsync(int? port = null)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                if (_wifi.Connected) _wifi.Disconnect();
                if (_usb.Connected) _usb.Disconnect();
                _usb.Connect(port);
                _cachedMainBase = 0;
                _cachedLandmarkBlockAddr = 0;
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                try { if (_wifi.Connected) _wifi.Disconnect(); } catch { }
                try { if (_usb.Connected) _usb.Disconnect(); } catch { }
                _cachedMainBase = 0;
                _cachedLandmarkBlockAddr = 0;
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private void EnsureConnected()
    {
        if (!IsConnected)
            throw new InvalidOperationException("Not connected to Switch. Connect via Wi-Fi or USB first.");
    }

    private ulong ResolvePointerUnlocked(long[] jumps, string usbExpr, long finalAdd = 0)
    {
        if (_usb.Connected)
            return PointerUtil.GetPointerAddressFromExpression(_usb, usbExpr);

        ulong addr = _wifi.FollowMainPointer(jumps);
        if (addr == 0)
            return 0;
        return finalAdd == 0 ? addr : (ulong)((long)addr + finalAdd);
    }

    private ulong ResolveAllJumpsUnlocked(long[] jumps)
    {
        return _usb.Connected
            ? _usb.FollowMainPointer(jumps)
            : _wifi.FollowMainPointer(jumps);
    }

    private ulong GetMainBaseUnlocked()
    {
        if (_cachedMainBase != 0)
            return _cachedMainBase;
        _cachedMainBase = _usb.Connected ? _usb.GetMainNsoBase() : _wifi.GetMainNsoBase();
        return _cachedMainBase;
    }

    private readonly record struct ActiveRideTarget(int RideIndex, ulong TransformNode, ulong PhysicsComp);

    private static bool IsFiniteNonZeroPos(Vector3 v) =>
        float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z) &&
        (v.x != 0f || v.y != 0f || v.z != 0f);

    private static bool IsValidQuaternion(byte[] q)
    {
        if (q.Length < 16)
            return false;
        float qx = BitConverter.ToSingle(q, 0);
        float qy = BitConverter.ToSingle(q, 4);
        float qz = BitConverter.ToSingle(q, 8);
        float qw = BitConverter.ToSingle(q, 12);
        if (!float.IsFinite(qx) || !float.IsFinite(qy) || !float.IsFinite(qz) || !float.IsFinite(qw))
            return false;
        float normSq = (qx * qx) + (qy * qy) + (qz * qz) + (qw * qw);
        return normSq > 1e-4f;
    }

    private ulong ResolveGflControlBlockUnlocked(ulong ctrlBlock)
    {
        if (ctrlBlock < 0x10000000UL)
            return 0UL;
        ulong raw = DerefUnlocked(ctrlBlock + PLAOffsets.GflControlBlockObjPtrOffset);
        return raw >= 0x10000000UL + PLAOffsets.GflControlBlockObjBias
            ? raw - PLAOffsets.GflControlBlockObjBias
            : 0UL;
    }

    private ulong ResolveObjectHandleUnlocked(ulong handle)
    {
        if (handle == 0UL)
            return 0UL;
        ulong handleMgr = ResolvePointerUnlocked(PLAOffsets.ObjectHandleManagerJumps, PLAOffsets.ObjectHandleManagerExpr);
        if (handleMgr < 0x10000000UL)
            return 0UL;

        ulong maxCount = DerefUnlocked(handleMgr + PLAOffsets.HandleMgrMaxCountOffset);
        ulong idx = handle & 0xFFFFFFFFUL;
        if (idx >= maxCount)
            return 0UL;

        ulong baseOffset = DerefUnlocked(handleMgr + PLAOffsets.HandleMgrBaseOffset);
        ulong chunkArray = DerefUnlocked(handleMgr + PLAOffsets.HandleMgrChunkArrayOffset);
        if (chunkArray < 0x10000000UL)
            return 0UL;

        ulong slot = baseOffset + idx;
        ulong chunkPtr = DerefUnlocked(chunkArray + ((slot >> 7) * 8UL));
        if (chunkPtr < 0x10000000UL)
            return 0UL;

        ulong ctrlBlock = chunkPtr + ((slot & 0x7FUL) * PLAOffsets.HandleChunkEntryStride);
        ulong storedHandle = DerefUnlocked(ctrlBlock);
        if (storedHandle != handle)
            return 0UL;

        return ResolveGflControlBlockUnlocked(ctrlBlock);
    }

    private ActiveRideTarget? TryResolveActiveRideUnlocked()
    {
        try
        {
            ulong rideMgr = ResolvePointerUnlocked(PLAOffsets.RideManagerJumps, PLAOffsets.RideManagerExpr);
            if (rideMgr < 0x10000000UL)
                return null;

            byte[] hdr = ActiveRW.ReadBytes(rideMgr + PLAOffsets.RideIsRidingOffset, 8, RWMethod.Absolute);
            if (hdr.Length < 8)
                return null;

            bool isRiding = hdr[0] != 0;
            int rideIdx = BitConverter.ToInt32(hdr, 4);
            if (!isRiding || rideIdx < 0 || rideIdx >= PLAOffsets.RideMountCount)
                return null;

            ulong rideObjCtrl = DerefUnlocked(rideMgr + PLAOffsets.RideArrayOffset + ((ulong)rideIdx * PLAOffsets.RideEntryStride));
            ulong rideObj = ResolveGflControlBlockUnlocked(rideObjCtrl);
            if (rideObj == 0UL)
                return null;

            ulong ctrlHandle = DerefUnlocked(rideObj + PLAOffsets.RideObjControllerHandleOffset);
            ulong rideCtrl = ResolveObjectHandleUnlocked(ctrlHandle);

            ulong xformNode = 0UL;
            if (rideCtrl != 0UL)
                xformNode = ResolveGflControlBlockUnlocked(DerefUnlocked(rideCtrl + PLAOffsets.ComponentTransformCtrlOffset));
            if (xformNode == 0UL)
                xformNode = ResolveGflControlBlockUnlocked(DerefUnlocked(rideObj + PLAOffsets.ComponentTransformCtrlOffset));

            ulong physComp = rideCtrl != 0UL
                ? ResolveGflControlBlockUnlocked(DerefUnlocked(rideCtrl + PLAOffsets.CharCtrlPhysicsCtrlOffset))
                : 0UL;

            if (xformNode == 0UL && physComp == 0UL)
                return null;

            return new ActiveRideTarget(rideIdx, xformNode, physComp);
        }
        catch
        {
            return null;
        }
    }

    public async Task<Vector3> GetPlayerPosAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                var ride = TryResolveActiveRideUnlocked();
                if (ride is ActiveRideTarget r)
                {
                    if (r.TransformNode != 0UL)
                    {
                        try
                        {
                            byte[] rb = ActiveRW.ReadBytes(r.TransformNode + PLAOffsets.TransformPosOffset, 12, RWMethod.Absolute);
                            if (rb.Length >= 12)
                            {
                                var pos = new Vector3(
                                    BitConverter.ToSingle(rb, 0),
                                    BitConverter.ToSingle(rb, 4),
                                    BitConverter.ToSingle(rb, 8));
                                if (IsFiniteNonZeroPos(pos))
                                    return pos;
                            }
                        }
                        catch { }
                    }

                    if (r.PhysicsComp != 0UL)
                    {
                        try
                        {
                            ulong proxy = DerefUnlocked(r.PhysicsComp + PLAOffsets.PhysProxyPtrOffset);
                            if (proxy >= 0x10000000UL)
                            {
                                byte[] pb = ActiveRW.ReadBytes(proxy + PLAOffsets.PhysProxyPosOffset, 12, RWMethod.Absolute);
                                if (pb.Length >= 12)
                                {
                                    var pos = new Vector3(
                                        BitConverter.ToSingle(pb, 0),
                                        BitConverter.ToSingle(pb, 4),
                                        BitConverter.ToSingle(pb, 8));
                                    if (IsFiniteNonZeroPos(pos))
                                        return pos;
                                }
                            }
                        }
                        catch { }
                    }
                }

                ulong addr = ResolvePointerUnlocked(PLAOffsets.PlayerCoordJumps, PLAOffsets.PlayerCoordExpr, PLAOffsets.PlayerCoordFinal);
                if (addr == 0)
                    throw new InvalidOperationException("Player coordinate pointer resolved to 0. Load into the game world.");
                byte[] b = ActiveRW.ReadBytes(addr, 12, RWMethod.Absolute);
                if (b.Length < 12)
                    throw new InvalidOperationException("Short read for player position.");
                return new Vector3(
                    BitConverter.ToSingle(b, 0),
                    BitConverter.ToSingle(b, 4),
                    BitConverter.ToSingle(b, 8));
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task SetPlayerPosAsync(float x, float y, float z)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                EnsureConnected();
                byte[] buf = new byte[12];
                Buffer.BlockCopy(BitConverter.GetBytes(x), 0, buf, 0, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(y), 0, buf, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(z), 0, buf, 8, 4);

                bool wroteRide = false;
                var ride = TryResolveActiveRideUnlocked();
                if (ride is ActiveRideTarget r)
                {
                    byte[] rot = new byte[16];
                    bool haveValidRot = false;
                    if (r.TransformNode != 0UL)
                    {
                        try
                        {
                            byte[] curRot = ActiveRW.ReadBytes(r.TransformNode + PLAOffsets.TransformRotOffset, 16, RWMethod.Absolute);
                            if (IsValidQuaternion(curRot))
                            {
                                Buffer.BlockCopy(curRot, 0, rot, 0, 16);
                                haveValidRot = true;
                            }
                        }
                        catch { }
                    }
                    if (!haveValidRot)
                        Buffer.BlockCopy(BitConverter.GetBytes(1f), 0, rot, 12, 4); // identity (0, 0, 0, 1)

                    if (r.PhysicsComp != 0UL)
                    {
                        byte[] stateBytes = ActiveRW.ReadBytes(r.PhysicsComp + PLAOffsets.PhysStateOffset, 4, RWMethod.Absolute);
                        int state = stateBytes.Length >= 4 ? BitConverter.ToInt32(stateBytes, 0) : 0;
                        if (state == PLAOffsets.PhysStateActive)
                        {
                            byte[] warpPayload = new byte[32];
                            Buffer.BlockCopy(buf, 0, warpPayload, 0, 12);
                            // warpPayload[12..15] remains 0f
                            Buffer.BlockCopy(rot, 0, warpPayload, 16, 16);
                            ActiveRW.WriteBytes(warpPayload, r.PhysicsComp + PLAOffsets.PhysWarpPosOffset, RWMethod.Absolute);
                            // Write warp pending flag AFTER +0x90..+0xAF so the physics tick never reads stale rotation or partial coords
                            ActiveRW.WriteBytes([1], r.PhysicsComp + PLAOffsets.PhysWarpFlagOffset, RWMethod.Absolute);
                            wroteRide = true;
                        }
                    }

                    if (r.TransformNode != 0UL)
                    {
                        ActiveRW.WriteBytes(buf, r.TransformNode + PLAOffsets.TransformPosOffset, RWMethod.Absolute);
                        ActiveRW.WriteBytes([1], r.TransformNode + PLAOffsets.TransformDirtyOffset, RWMethod.Absolute);
                        wroteRide = true;
                    }
                }

                ulong addr = ResolvePointerUnlocked(PLAOffsets.PlayerCoordJumps, PLAOffsets.PlayerCoordExpr, PLAOffsets.PlayerCoordFinal);
                if (addr != 0)
                    ActiveRW.WriteBytes(buf, addr, RWMethod.Absolute);
                else if (!wroteRide)
                    throw new InvalidOperationException("Player coordinate pointer resolved to 0. Load into the game world.");
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public Task SetPlayerPosAsync(Vector3 pos, float yOffset = 0f) => SetPlayerPosAsync(pos.x, pos.y + yOffset, pos.z);

    public async Task MovePlayerAsync(float dx, float dz)
    {
        var cur = await GetPlayerPosAsync().ConfigureAwait(false);
        await SetPlayerPosAsync(cur.x + dx, cur.y, cur.z + dz).ConfigureAwait(false);
    }

    public async Task<(WeatherType Weather, bool IsForced)> GetWeatherAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong weatherBase = ResolvePointerUnlocked(PLAOffsets.WeatherJumps, PLAOffsets.WeatherExpr);
                if (weatherBase == 0)
                    throw new InvalidOperationException("Weather pointer resolved to 0. Load into the game world.");
                byte[] bytes = ActiveRW.ReadBytes(weatherBase + 0xB4, 16, RWMethod.Absolute);
                int b4 = BitConverter.ToInt32(bytes, 0);
                int b8 = BitConverter.ToInt32(bytes, 4);
                int bc = BitConverter.ToInt32(bytes, 8);
                int c0 = BitConverter.ToInt32(bytes, 12);
                int active = c0 != 0 ? c0 : bc != 0 ? bc : b8 != 0 ? b8 : b4;
                return ((WeatherType)active, c0 != 0);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task SetWeatherAsync(WeatherType weather)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                EnsureConnected();
                ulong weatherBase = ResolvePointerUnlocked(PLAOffsets.WeatherJumps, PLAOffsets.WeatherExpr);
                if (weatherBase == 0)
                    throw new InvalidOperationException("Weather pointer resolved to 0. Load into the game world.");
                ActiveRW.WriteBytes(BitConverter.GetBytes((int)weather), weatherBase + 0xC0, RWMethod.Absolute);
                ActiveRW.WriteBytes(BitConverter.GetBytes(1), weatherBase + 0x16C, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<GameTime> GetTimeAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong timeAddr = ResolvePointerUnlocked(PLAOffsets.TimeJumps, PLAOffsets.TimeExpr, PLAOffsets.TimeFinal);
                if (timeAddr == 0)
                    timeAddr = ResolvePointerUnlocked(PLAOffsets.TimeFallbackJumps, PLAOffsets.TimeFallbackExpr, PLAOffsets.TimeFinal);
                if (timeAddr == 0)
                    throw new InvalidOperationException("Time pointer resolved to 0. Load into the game world.");
                byte[] bytes = ActiveRW.ReadBytes(timeAddr, 12, RWMethod.Absolute);
                double totalMinutes = BitConverter.ToDouble(bytes, 0);
                double normalized = totalMinutes % 1440.0;
                if (normalized < 0)
                    normalized += 1440.0;

                int totalSeconds = (int)Math.Floor(normalized * 60.0 + 1e-6) % 86400;
                return new GameTime
                {
                    Hour = totalSeconds / 3600,
                    Minute = (totalSeconds % 3600) / 60,
                    Second = totalSeconds % 60,
                    TotalMinutes = normalized,
                };
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task SetTimeAsync(int hour, int minute, int second)
    {
        hour = Math.Clamp(hour, 0, 23);
        minute = Math.Clamp(minute, 0, 59);
        second = Math.Clamp(second, 0, 59);
        double totalMinutes = (hour * 60.0) + minute + (second / 60.0);
        byte[] bytes = new byte[12];
        Buffer.BlockCopy(BitConverter.GetBytes(totalMinutes), 0, bytes, 0, 8);
        Buffer.BlockCopy(BitConverter.GetBytes(hour), 0, bytes, 8, 4);

        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                EnsureConnected();
                ulong timeAddr = ResolvePointerUnlocked(PLAOffsets.TimeJumps, PLAOffsets.TimeExpr, PLAOffsets.TimeFinal);
                if (timeAddr == 0)
                    timeAddr = ResolvePointerUnlocked(PLAOffsets.TimeFallbackJumps, PLAOffsets.TimeFallbackExpr, PLAOffsets.TimeFinal);
                if (timeAddr == 0)
                    throw new InvalidOperationException("Time pointer resolved to 0. Load into the game world.");
                ActiveRW.WriteBytes(bytes, timeAddr, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<bool> IsOnOverworldAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                if (!IsConnected)
                    return false;
                try
                {
                    ulong addr = ResolvePointerUnlocked(PLAOffsets.OverworldJumps, PLAOffsets.OverworldExpr, PLAOffsets.OverworldFinal);
                    if (addr == 0)
                        return false;
                    byte[] b = ActiveRW.ReadBytes(addr, 1, RWMethod.Absolute);
                    return b.Length >= 1 && b[0] == 1;
                }
                catch
                {
                    return false;
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<(bool HasCharm, int CompleteCount, int PerfectCount)> SyncTrainerSaveDataAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();

                // Read Pokedex block (0x02168706) straight into PermuteMMO.Lib.SaveFileParameter
                ulong dexAddr = ResolvePointerUnlocked(PLAOffsets.PokedexJumps, PLAOffsets.PokedexExpr, PLAOffsets.PokedexOffset);
                if (dexAddr == 0)
                    throw new InvalidOperationException("Pokédex pointer resolved to 0.");

                byte[] dexBytes = ActiveRW.ReadBytes(dexAddr, PLAOffsets.PokedexSize, RWMethod.Absolute);
                var backing = SaveFileParameter.BackingArray.Span;
                int copyLen = Math.Min(dexBytes.Length, backing.Length);
                dexBytes.AsSpan(0, copyLen).CopyTo(backing);

                // Read Key Items pouch to detect Shiny Charm (item ID 632)
                bool hasCharm = false;
                ulong keyItemsAddr = ResolvePointerUnlocked(PLAOffsets.KeyItemsJumps, PLAOffsets.KeyItemsExpr, PLAOffsets.KeyItemsOffset);
                if (keyItemsAddr != 0)
                {
                    byte[] keyBytes = ActiveRW.ReadBytes(keyItemsAddr, PLAOffsets.KeyItemsSize, RWMethod.Absolute);
                    for (int i = 0; i + 4 <= keyBytes.Length; i += 4)
                    {
                        ushort itemId = BinaryPrimitives.ReadUInt16LittleEndian(keyBytes.AsSpan(i));
                        ushort qty = BinaryPrimitives.ReadUInt16LittleEndian(keyBytes.AsSpan(i + 2));
                        if (itemId == PLAOffsets.ShinyCharmItemId && qty > 0)
                        {
                            hasCharm = true;
                            break;
                        }
                    }
                }

                SaveFileParameter.HasCharm = hasCharm;
                SaveFileParameter.UseSaveFileShinyRolls = true;

                int complete = 0, perfect = 0;
                var dex = SaveFileParameter.Pokedex;
                for (ushort s = 1; s <= 905; s++)
                {
                    try
                    {
                        if (dex.IsPerfect(s))
                        {
                            perfect++;
                            complete++;
                        }
                        else if (dex.IsComplete(s))
                        {
                            complete++;
                        }
                    }
                    catch { }
                }

                HasSyncedTrainer = true;
                HasShinyCharm = hasCharm;
                CompleteDexCount = complete;
                PerfectDexCount = perfect;
                return (hasCharm, complete, perfect);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<byte[]> ReadMassOutbreakBlockAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong blk = ResolvePointerUnlocked(PLAOffsets.OutbreakBlockJumps, PLAOffsets.OutbreakBlockExpr);
                if (blk == 0)
                    throw new InvalidOperationException("Outbreak block pointer resolved to 0.");
                return ActiveRW.ReadBytes(blk + PLAOffsets.MassOutbreakOffset, PLAOffsets.MassOutbreakSize, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<byte[]> ReadMassiveMassOutbreakBlockAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong blk = ResolvePointerUnlocked(PLAOffsets.OutbreakBlockJumps, PLAOffsets.OutbreakBlockExpr);
                if (blk == 0)
                    throw new InvalidOperationException("Outbreak block pointer resolved to 0.");
                return ActiveRW.ReadBytes(blk + PLAOffsets.MassiveOutbreakOffset, PLAOffsets.MassiveOutbreakSize, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<byte[]> ReadSingleOutbreakRawAsync(bool isMmo, int blockAreaIndex, int spawnerIndex)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong blk = ResolvePointerUnlocked(PLAOffsets.OutbreakBlockJumps, PLAOffsets.OutbreakBlockExpr);
                if (blk == 0)
                    return [];
                if (isMmo)
                {
                    ulong offset = (ulong)PLAOffsets.MassiveOutbreakOffset
                        + (ulong)(blockAreaIndex * PermuteMMO.Lib.MassiveOutbreakArea8a.SIZE)
                        + 0x10UL
                        + (ulong)(spawnerIndex * PermuteMMO.Lib.MassiveOutbreakSpawner8a.SIZE);
                    return ActiveRW.ReadBytes(blk + offset, PermuteMMO.Lib.MassiveOutbreakSpawner8a.SIZE, RWMethod.Absolute);
                }
                else
                {
                    ulong offset = (ulong)PLAOffsets.MassOutbreakOffset
                        + (ulong)(blockAreaIndex * PermuteMMO.Lib.MassOutbreakSpawner8a.SIZE);
                    return ActiveRW.ReadBytes(blk + offset, PermuteMMO.Lib.MassOutbreakSpawner8a.SIZE, RWMethod.Absolute);
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<byte[]> ReadSingleSpawnerRawAsync(int groupId)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong baseAddr = ResolvePointerUnlocked(PLAOffsets.SpawnerTableJumps, PLAOffsets.SpawnerTableExpr);
                if (baseAddr == 0)
                    return [];
                ulong addr = baseAddr + (ulong)(PLAOffsets.SpawnerHeaderOffset + groupId * PLAOffsets.SpawnerStride);
                return ActiveRW.ReadBytes(addr, PLAOffsets.SpawnerStride, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<(ulong BaseAddr, byte[] Data)> ReadSpawnerTableRawAsync(int maxGroups = AreaSpawnerSet8a.EntryCount)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong baseAddr = ResolvePointerUnlocked(PLAOffsets.SpawnerTableJumps, PLAOffsets.SpawnerTableExpr);
                if (baseAddr == 0)
                    throw new InvalidOperationException("Spawner table pointer resolved to 0.");

                byte[] sizeBytes = ActiveRW.ReadBytes(baseAddr + 0x18, 4, RWMethod.Absolute);
                uint rawSize = sizeBytes.Length >= 4 ? BitConverter.ToUInt32(sizeBytes, 0) : 0;
                int bytesToRead = maxGroups * PLAOffsets.SpawnerStride;
                if (rawSize > 0)
                {
                    int available = (int)Math.Min(rawSize, (uint)bytesToRead);
                    if (available >= PLAOffsets.SpawnerStride)
                        bytesToRead = available;
                }

                byte[] data = ActiveRW.ReadBytes(baseAddr + PLAOffsets.SpawnerHeaderOffset, bytesToRead, RWMethod.Absolute);
                return (baseAddr, data);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<(ulong OrigGroupSeed, ulong MetaGroupSeed, ulong SpawnerHash, bool IsOriginal, int ActiveSlots)> ReadSpawnerInfoAsync(int groupId)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong baseAddr = ResolvePointerUnlocked(PLAOffsets.SpawnerTableJumps, PLAOffsets.SpawnerTableExpr);
                if (baseAddr == 0)
                    return (0UL, 0UL, 0UL, false, 0);

                ulong addr = baseAddr + (ulong)(PLAOffsets.SpawnerHeaderOffset + groupId * PLAOffsets.SpawnerStride);
                byte[] bytes = ActiveRW.ReadBytes(addr, PLAOffsets.SpawnerStride, RWMethod.Absolute);
                if (bytes.Length < PLAOffsets.SpawnerStride)
                    return (0UL, 0UL, 0UL, false, 0);

                var sp = new Spawner8a(bytes);
                ulong slot0GenSeed = sp[0].GenerateSeed;
                ulong orig = slot0GenSeed != 0 ? sp.ComputeGroupSeed() : sp.Meta.GroupSeed;
                bool isOrig = slot0GenSeed != 0 && sp.IsOriginalSeed(orig);
                int active = 0;
                for (int s = 0; s < Spawner8a.EntryCount; s++)
                {
                    var slot = sp[s];
                    if (slot.IsEmpty == 0 && slot.IsDead == 0 && slot.GenerateSeed != 0)
                        active++;
                }
                return (orig, sp.Meta.GroupSeed, sp.Meta.SpawnerHash, isOrig, active);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<(int GroupId, ulong OrigGroupSeed, ulong MetaGroupSeed, ulong SpawnerHash, bool IsOriginal)?> FindSpawnerByHashesAsync(ulong[] hashes)
    {
        if (hashes.Length == 0)
            return null;
        var hashSet = new HashSet<ulong>(hashes);
        var (_, raw) = await ReadSpawnerTableRawAsync(AreaSpawnerSet8a.EntryCount).ConfigureAwait(false);
        int groupCount = raw.Length / Spawner8a.SIZE;
        for (int g = 0; g < groupCount; g++)
        {
            var sp = new Spawner8a(raw.AsSpan(g * Spawner8a.SIZE, Spawner8a.SIZE));
            ulong h = sp.Meta.SpawnerHash;
            if (!hashSet.Contains(h))
                continue;

            ulong slot0GenSeed = sp[0].GenerateSeed;
            ulong orig = slot0GenSeed != 0 ? sp.ComputeGroupSeed() : sp.Meta.GroupSeed;
            bool isOrig = slot0GenSeed != 0 && sp.IsOriginalSeed(orig);
            return (g, orig, sp.Meta.GroupSeed, h, isOrig);
        }
        return null;
    }

    public async Task<ulong> ReadSpawnerGeneratorSeedAsync(int groupId)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong baseAddr = ResolvePointerUnlocked(PLAOffsets.SpawnerTableJumps, PLAOffsets.SpawnerTableExpr);
                if (baseAddr == 0)
                    return 0UL;
                ulong addr = baseAddr + (ulong)(PLAOffsets.SpawnerHeaderOffset + groupId * PLAOffsets.SpawnerStride + 0x20);
                byte[] bytes = ActiveRW.ReadBytes(addr, 8, RWMethod.Absolute);
                return bytes.Length >= 8 ? BitConverter.ToUInt64(bytes, 0) : 0UL;
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<ulong> ReadDistortionSeedAsync(HisuiArea area, int slotIndex)
    {
        var (_, baseOff, _, _) = PLAOffsets.GetDistortionInfo(area);
        long[] jumps = [0x42CC4D8, 0xC0, 0x1C0, baseOff + slotIndex * 0x8, 0x18, 0x430];

        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong addr = ResolveAllJumpsUnlocked(jumps);
                if (addr == 0)
                    return 0UL;
                byte[] bytes = ActiveRW.ReadBytes(addr + 0xC0, 8, RWMethod.Absolute);
                if (bytes.Length < 8)
                    return 0UL;
                ulong genSeed = BitConverter.ToUInt64(bytes, 0);
                return genSeed == 0 ? 0UL : unchecked(genSeed - PLAOffsets.GroupSeedSubConst);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task<List<BattleWildEntry>> ReadBattleWildsAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                var list = new List<BattleWildEntry>();

                int partyCount = 0;
                ulong partyAddr = ResolvePointerUnlocked(PLAOffsets.PartyJumps, PLAOffsets.PartyExpr);
                if (partyAddr != 0)
                {
                    byte[] pc = ActiveRW.ReadBytes(partyAddr + 0x88, 1, RWMethod.Absolute);
                    if (pc.Length >= 1)
                        partyCount = Math.Clamp((int)pc[0], 0, 6);
                }

                ulong wildBase = ResolvePointerUnlocked(PLAOffsets.WildBattleJumps, PLAOffsets.WildBattleExpr);
                if (wildBase == 0)
                    return list;

                byte[] totalBytes = ActiveRW.ReadBytes(wildBase + 0x1A0, 4, RWMethod.Absolute);
                uint total = totalBytes.Length >= 4 ? BitConverter.ToUInt32(totalBytes, 0) : 0;
                if (total == 0 || total > 30 || total <= (uint)partyCount)
                    return list;

                int wildCount = (int)(total - (uint)partyCount);

                for (int i = 0; i < wildCount; i++)
                {
                    ulong ptr = DerefUnlocked(wildBase + (ulong)(0xB0 + 8 * (i + partyCount)));
                    if (ptr < 0x10000000UL) continue;
                    ptr = DerefUnlocked(ptr + 0x70);
                    if (ptr < 0x10000000UL) continue;
                    ptr = DerefUnlocked(ptr + 0x60);
                    if (ptr < 0x10000000UL) continue;
                    ptr = DerefUnlocked(ptr + 0x98);
                    if (ptr < 0x10000000UL) continue;
                    ptr = DerefUnlocked(ptr + 0x10);
                    if (ptr < 0x10000000UL) continue;

                    byte[] raw = ActiveRW.ReadBytes(ptr, PLAOffsets.Pa8Size, RWMethod.Absolute);
                    if (raw.Length < PLAOffsets.Pa8Size) continue;
                    var pk = new PA8(raw);
                    if (pk.Species == 0 || pk.Species > 905 || !pk.Valid) continue;
                    list.Add(new BattleWildEntry { SlotIndex = i + 1, Entity = pk });
                }

                return list;
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private ulong DerefUnlocked(ulong addr)
    {
        byte[] b = ActiveRW.ReadBytes(addr, 8, RWMethod.Absolute);
        return b.Length >= 8 ? BitConverter.ToUInt64(b, 0) : 0UL;
    }

    public async Task<List<PA8>> ReadBoxRangeAsync(int boxIndex, int startSlot, int count)
    {
        boxIndex = Math.Clamp(boxIndex, 0, PLAOffsets.BoxCount - 1);
        startSlot = Math.Clamp(startSlot, 0, PLAOffsets.BoxSlots - 1);
        count = Math.Clamp(count, 1, PLAOffsets.BoxSlots - startSlot);

        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();
                ulong boxStart = ResolvePointerUnlocked(PLAOffsets.BoxStartJumps, PLAOffsets.BoxStartExpr, PLAOffsets.BoxStartOffset);
                if (boxStart == 0)
                    throw new InvalidOperationException("Box pointer resolved to 0.");

                var result = new List<PA8>();
                for (int i = 0; i < count; i++)
                {
                    int absSlot = boxIndex * PLAOffsets.BoxSlots + startSlot + i;
                    ulong slotAddr = boxStart + (ulong)(absSlot * PLAOffsets.Pa8Size);
                    byte[] raw = ActiveRW.ReadBytes(slotAddr, PLAOffsets.Pa8Size, RWMethod.Absolute);
                    if (raw.Length < PLAOffsets.Pa8Size) continue;
                    var pk = new PA8(raw);
                    if (pk.Species > 0 && pk.ChecksumValid)
                        result.Add(pk);
                }
                return result;
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task SetInvincibleAsync(bool enable)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                EnsureConnected();
                ulong mainBase = GetMainBaseUnlocked();
                if (mainBase == 0)
                    throw new InvalidOperationException("Failed to read main NSO base address.");
                byte[] insn = BitConverter.GetBytes(enable ? PLAOffsets.InvinciblePatch : PLAOffsets.InvincibleOriginal);
                ActiveRW.WriteBytes(insn, mainBase + PLAOffsets.InvincibleTrainer1Offset, RWMethod.Absolute);
                ActiveRW.WriteBytes(insn, mainBase + PLAOffsets.InvincibleTrainer2Offset, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task TriggerDistortionAsync(CancellationToken ct = default)
    {
        ulong mainBase;
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            mainBase = await Task.Run(() =>
            {
                EnsureConnected();
                ulong mb = GetMainBaseUnlocked();
                if (mb == 0)
                    throw new InvalidOperationException("Failed to read main NSO base address.");
                ActiveRW.WriteBytes(BitConverter.GetBytes(PLAOffsets.ActivateDistortionPatch), mb + PLAOffsets.ActivateDistortionCodeOffset, RWMethod.Absolute);
                return mb;
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }

        await Task.Delay(500, ct).ConfigureAwait(false);

        await _ioLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                if (IsConnected && mainBase != 0)
                    ActiveRW.WriteBytes(BitConverter.GetBytes(PLAOffsets.ActivateDistortionOriginal), mainBase + PLAOffsets.ActivateDistortionCodeOffset, RWMethod.Absolute);
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task ClickAsync(SwitchButton button, int delayAfterMs = 0, CancellationToken ct = default)
    {
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                EnsureConnected();
                ActiveRW.SendBytes(SwitchCommand.Click(button, crlf: !_usb.Connected));
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
        if (delayAfterMs > 0)
            await Task.Delay(delayAfterMs, ct).ConfigureAwait(false);
    }

    public async Task SetStickAsync(SwitchStick stick, int x, int y, int durationMs = 0, CancellationToken ct = default)
    {
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                EnsureConnected();
                ActiveRW.SendBytes(SwitchCommand.SetStick(stick, x, y, crlf: !_usb.Connected));
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
        if (durationMs > 0)
        {
            await Task.Delay(durationMs, ct).ConfigureAwait(false);
            await ResetStickAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task ResetStickAsync(CancellationToken ct = default)
    {
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                if (!IsConnected) return;
                ActiveRW.SendBytes(SwitchCommand.ResetStick(SwitchStick.LEFT, crlf: !_usb.Connected));
                ActiveRW.SendBytes(SwitchCommand.ResetStick(SwitchStick.RIGHT, crlf: !_usb.Connected));
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task DetachControllerAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                if (IsConnected)
                    ActiveRW.SendBytes(SwitchCommand.DetachController(crlf: !_usb.Connected));
            }).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task InitializeControllerAsync(Action<string>? log = null, CancellationToken ct = default)
    {
        log?.Invoke("Initializing virtual controller...");
        await DetachControllerAsync().ConfigureAwait(false);
        await Task.Delay(500, ct).ConfigureAwait(false);
        await ResetStickAsync(ct).ConfigureAwait(false);
        await Task.Delay(1000, ct).ConfigureAwait(false);
        await ClickAsync(SwitchButton.B, 500, ct).ConfigureAwait(false);
        log?.Invoke("Virtual controller initialized.");
    }

    public async Task CloseAndRestartGameAsync(Action<string>? log, CancellationToken ct)
    {
        bool wasOnOverworld = await IsOnOverworldAsync().ConfigureAwait(false);
        log?.Invoke("Closing game...");
        await ClickAsync(SwitchButton.B, 500, ct).ConfigureAwait(false);

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            log?.Invoke(attempt == 1 ? "Sending HOME button..." : $"Sending HOME button (retry {attempt}/3)...");
            await ClickAsync(SwitchButton.HOME, 2200, ct).ConfigureAwait(false);

            if (!wasOnOverworld)
                break;

            bool stillOnOverworld = await IsOnOverworldAsync().ConfigureAwait(false);
            if (!stillOnOverworld)
                break;

            log?.Invoke($"HOME did not leave overworld (attempt {attempt}/3); re-initializing virtual controller...");
            await DetachControllerAsync().ConfigureAwait(false);
            await Task.Delay(500, ct).ConfigureAwait(false);
            await ResetStickAsync(ct).ConfigureAwait(false);
            await Task.Delay(1000, ct).ConfigureAwait(false);
        }

        log?.Invoke("Closing game (X -> A)...");
        await ClickAsync(SwitchButton.X, 1000, ct).ConfigureAwait(false);
        await ClickAsync(SwitchButton.A, 5000, ct).ConfigureAwait(false);

        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _cachedMainBase = 0;
        }
        finally
        {
            _ioLock.Release();
        }

        log?.Invoke("Relaunching game (A -> A)...");
        await ClickAsync(SwitchButton.A, 1500, ct).ConfigureAwait(false);
        await ClickAsync(SwitchButton.A, 1500, ct).ConfigureAwait(false);

        // Wait for title screen load then mash A until overworld
        log?.Invoke("Waiting 12s for game boot...");
        await Task.Delay(12_000, ct).ConfigureAwait(false);
        int safety = 0;
        bool rescueLogged = false;
        while (!ct.IsCancellationRequested && safety < 90)
        {
            if (await IsOnOverworldAsync().ConfigureAwait(false))
            {
                await Task.Delay(1500, ct).ConfigureAwait(false);
                if (await IsOnOverworldAsync().ConfigureAwait(false))
                {
                    await Task.Delay(2000, ct).ConfigureAwait(false);
                    log?.Invoke("Back on overworld.");
                    return;
                }
            }

            if (safety == 60 && !rescueLogged)
            {
                log?.Invoke("Still waiting for overworld after 60 checks; switching to slower A-press rescue interval (3s)...");
                rescueLogged = true;
            }

            await ClickAsync(SwitchButton.A, safety >= 60 ? 3000 : 1000, ct).ConfigureAwait(false);
            safety++;
        }

        log?.Invoke("Warning: timed out waiting for overworld after restarting game.");
    }

    public async Task<(ulong BlockAddr, byte[] Data)> ReadLandmarkBlockRawAsync(
        IReadOnlySet<ulong>? knownHashes = null,
        Action<string>? progress = null,
        CancellationToken ct = default)
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                EnsureConnected();

                if (_cachedLandmarkBlockAddr != 0)
                {
                    try
                    {
                        byte[] cached = ActiveRW.ReadBytes(_cachedLandmarkBlockAddr, PLAOffsets.LandmarkBlockBytes, RWMethod.Absolute);
                        if (cached.Length >= PLAOffsets.LandmarkBlockBytes && LandmarkScanner.LooksLikeLandmarkBlock(cached, knownHashes))
                            return (_cachedLandmarkBlockAddr, cached);
                    }
                    catch { }
                    _cachedLandmarkBlockAddr = 0;
                }

                ulong saveObj = ResolvePointerUnlocked(PLAOffsets.SaveDataObjectJumps, PLAOffsets.SaveDataObjectExpr);
                if (saveObj == 0)
                    throw new InvalidOperationException("Save data object pointer ([main+42BA6B0]) resolved to 0. Load into the game world first.");

                const int chunkSize = 0x40000; // 256 KB
                const int overlap = 0x2000;    // 8 KB overlap so blocks spanning chunk edges aren't missed
                ulong startAddr = saveObj + PLAOffsets.LandmarkRamScanStart;
                ulong endAddr = saveObj + PLAOffsets.LandmarkRamScanEnd;
                ulong totalRange = endAddr - startAddr;

                for (ulong addr = startAddr; addr < endAddr; addr += (ulong)(chunkSize - overlap))
                {
                    ct.ThrowIfCancellationRequested();
                    int readLen = (int)Math.Min((ulong)chunkSize, endAddr - addr);
                    if (readLen < PLAOffsets.LandmarkBlockBytes)
                        break;

                    int pct = (int)((addr - startAddr) * 100 / Math.Max(1UL, totalRange));
                    progress?.Invoke($"Scanning RAM for landmark block (0x0A49F0EF)... {pct}%");

                    byte[] chunk = ActiveRW.ReadBytes(addr, readLen, RWMethod.Absolute);
                    int foundOff = LandmarkScanner.FindLandmarkBlockOffsetInChunk(chunk, knownHashes);
                    if (foundOff >= 0)
                    {
                        ulong blockAddr = addr + (ulong)foundOff;
                        byte[] exact = ActiveRW.ReadBytes(blockAddr, PLAOffsets.LandmarkBlockBytes, RWMethod.Absolute);
                        if (exact.Length >= PLAOffsets.LandmarkBlockBytes && LandmarkScanner.LooksLikeLandmarkBlock(exact, knownHashes))
                        {
                            _cachedLandmarkBlockAddr = blockAddr;
                            return (blockAddr, exact);
                        }
                    }
                }

                throw new InvalidOperationException("Could not locate landmark block (0x0A49F0EF) in RAM. Make sure you are loaded into one of the 5 Hisui field areas (not Jubilife Village).");
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }
}

