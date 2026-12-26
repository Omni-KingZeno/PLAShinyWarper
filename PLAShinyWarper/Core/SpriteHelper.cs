using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public static class SpriteHelper
{
    private static readonly ConcurrentDictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static string SpritesRoot => Path.Combine(AppContext.BaseDirectory, "Resources", "Sprites");
    public static string MapsRoot => Path.Combine(AppContext.BaseDirectory, "Resources", "Maps");

    public static Image GetSprite(ushort species, ushort form = 0, bool shiny = false, bool alpha = false, int size = 64)
    {
        string key = $"{species}-{form}-{(shiny ? 1 : 0)}-{(alpha ? 1 : 0)}-{size}";
        return Cache.GetOrAdd(key, _ => BuildSprite(species, form, shiny, alpha, size)) ?? CreateFallback(species, shiny, alpha, size);
    }

    public static Bitmap? LoadMapIcon(string name)
    {
        string key = $"icon:{name}";
        return Cache.GetOrAdd(key, _ =>
        {
            string path = Path.Combine(MapsRoot, $"{name}.png");
            if (!File.Exists(path))
                return null;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var img = Image.FromStream(fs);
            return new Bitmap(img);
        });
    }

    private static Bitmap BuildSprite(ushort species, ushort form, bool shiny, bool alpha, int size)
    {
        Bitmap? raw = LoadRawSprite(species, form, shiny) ?? LoadRawSprite(species, 0, shiny);
        if (raw is null && shiny)
            raw = LoadRawSprite(species, form, false) ?? LoadRawSprite(species, 0, false);

        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Color.Transparent);

        if (raw is not null)
        {
            g.DrawImage(raw, new Rectangle(0, 0, size, size));
            raw.Dispose();
        }
        else
        {
            using var fb = CreateFallback(species, shiny, alpha, size);
            g.DrawImage(fb, 0, 0, size, size);
        }

        if (shiny)
        {
            using var brush = new SolidBrush(Color.FromArgb(235, 255, 215, 0));
            using var pen = new Pen(Color.FromArgb(220, 40, 30, 0), 1f);
            using var font = new Font("Segoe UI Symbol", Math.Max(8f, size * 0.24f), FontStyle.Bold);
            g.DrawString("★", font, Brushes.Black, size - size * 0.34f + 1, 1);
            g.DrawString("★", font, brush, size - size * 0.34f, 0);
        }

        if (alpha)
        {
            float d = Math.Max(14f, size * 0.28f);
            using var bg = new SolidBrush(Color.FromArgb(225, 210, 40, 40));
            using var f = new Font("Segoe UI", Math.Max(7f, size * 0.16f), FontStyle.Bold);
            g.FillEllipse(bg, 1, 1, d, d);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("α", f, Brushes.White, new RectangleF(1, 0, d, d), sf);
        }

        return bmp;
    }

    private static Bitmap? LoadRawSprite(ushort species, ushort form, bool shiny)
    {
        if (species == 0)
            return null;

        string dir = Path.Combine(SpritesRoot, shiny ? "Shiny" : "Non-Shiny");
        if (!Directory.Exists(dir))
            return null;

        foreach (string candidate in GetCandidateFilenames(species, form))
        {
            string path = Path.Combine(dir, candidate);
            if (!File.Exists(path))
                continue;
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var img = Image.FromStream(fs);
                return new Bitmap(img);
            }
            catch
            {
                // skip corrupted file
            }
        }
        return null;
    }

    private static IEnumerable<string> GetCandidateFilenames(ushort species, ushort form)
    {
        string rawName = SpeciesName.GetSpeciesName(species, 2);
        string slug = rawName.ToLowerInvariant()
            .Replace("♀", "-f")
            .Replace("♂", "-m")
            .Replace("'", "")
            .Replace("é", "e")
            .Replace(" ", "-");

        // Special naming in Pokemon-Sprites
        if (species == (ushort)Species.MimeJr)
            yield return "mime-jr..png";
        if (species == (ushort)Species.MrMime)
            yield return form == 1 ? "mr.-mime-galar.png" : "mr.-mime.png";
        if (species == (ushort)Species.PorygonZ)
            yield return "porygon-z.png";
        if (species == (ushort)Species.Unown && form > 0)
        {
            yield return form switch
            {
                >= 1 and <= 25 => $"unown-{(char)('a' + form)}.png",
                26 => "unown-!.png",
                27 => "unown-_.png",
                _ => "unown.png",
            };
        }

        string slugNoDot = slug.Replace(".", "");

        string? formSuffix = (species, form) switch
        {
            ((ushort)Species.Growlithe, 1) or ((ushort)Species.Arcanine, 1) or
            ((ushort)Species.Voltorb, 1) or ((ushort)Species.Electrode, 1) or
            ((ushort)Species.Typhlosion, 1) or ((ushort)Species.Qwilfish, 1) or
            ((ushort)Species.Sneasel, 1) or ((ushort)Species.Samurott, 1) or
            ((ushort)Species.Lilligant, 1) or ((ushort)Species.Zorua, 1) or
            ((ushort)Species.Zoroark, 1) or ((ushort)Species.Braviary, 1) or
            ((ushort)Species.Sliggoo, 1) or ((ushort)Species.Goodra, 1) or
            ((ushort)Species.Avalugg, 1) or ((ushort)Species.Decidueye, 1) => "hisui",
            ((ushort)Species.Vulpix, 1) or ((ushort)Species.Ninetales, 1) => "alola",
            ((ushort)Species.Dialga, 1) or ((ushort)Species.Palkia, 1) or ((ushort)Species.Giratina, 1) => "origin",
            ((ushort)Species.Tornadus, 1) or ((ushort)Species.Thundurus, 1) or
            ((ushort)Species.Landorus, 1) or ((ushort)Species.Enamorus, 1) => "therian",
            ((ushort)Species.Shellos, 1) or ((ushort)Species.Gastrodon, 1) => "east",
            ((ushort)Species.Burmy, 1) or ((ushort)Species.Wormadam, 1) => "sandy",
            ((ushort)Species.Burmy, 2) or ((ushort)Species.Wormadam, 2) => "trash",
            ((ushort)Species.Basculin, 1) => "blue",
            ((ushort)Species.Basculin, 2) => "white",
            ((ushort)Species.Basculegion, 1) => "f",
            ((ushort)Species.Shaymin, 1) => "sky",
            ((ushort)Species.Cherrim, 1) => "sunshine",
            ((ushort)Species.Rotom, 1) => "heat",
            ((ushort)Species.Rotom, 2) => "wash",
            ((ushort)Species.Rotom, 3) => "frost",
            ((ushort)Species.Rotom, 4) => "fan",
            ((ushort)Species.Rotom, 5) => "mow",
            _ => null,
        };

        if (formSuffix is not null)
        {
            yield return $"{slugNoDot}-{formSuffix}.png";
            yield return $"{slug}-{formSuffix}.png";
        }

        yield return $"{slugNoDot}.png";
        yield return $"{slug}.png";
    }

    private static Bitmap CreateFallback(ushort species, bool shiny, bool alpha, int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg = shiny ? Color.FromArgb(200, 180, 130, 15) : alpha ? Color.FromArgb(200, 150, 40, 40) : Color.FromArgb(200, 55, 65, 85);
        using var brush = new SolidBrush(bg);
        g.FillEllipse(brush, 3, 3, size - 6, size - 6);
        string text = species == 0 ? "?" : SpeciesName.GetSpeciesName(species, 2);
        if (text.Length > 3) text = text[..3];
        using var font = new Font("Segoe UI", Math.Max(7f, size * 0.22f), FontStyle.Bold);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, Brushes.White, new RectangleF(0, 0, size, size), sf);
        return bmp;
    }

    public static void ClearCache()
    {
        foreach (var kv in Cache)
            kv.Value?.Dispose();
        Cache.Clear();
    }
}

