using System.IO;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// The Mods shelf: the 9 bundled mod files (Data/Mods/*.wh.cpp, fetched
/// from the official public mod collection). Only the header block is read
/// (// @id, @name, @description, @version, @author) — never the mod code.
///
/// Zooyie does NOT run these mods; they run inside Windhawk. Export copies
/// a mod file to the user's Downloads folder, so it can be installed from
/// Windhawk's Explore tab (search the name, then Install).
/// </summary>
public static class ModCatalog
{
    public static List<ModInfo> Load()
    {
        var result = new List<ModInfo>();
        try
        {
            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "Mods");
            if (!Directory.Exists(dir))
            {
                return result;
            }

            foreach (var file in Directory.GetFiles(dir, "*.wh.cpp"))
            {
                var mod = ParseHeader(file);
                if (mod != null)
                {
                    result.Add(mod);
                }
            }
        }
        catch
        {
            // A missing or unreadable Mods folder just means an empty shelf.
        }

        result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    /// <summary>Reads only the // ==WindhawkMod== header block of one file.</summary>
    private static ModInfo? ParseHeader(string path)
    {
        string? id = null, name = null, description = null, version = null, author = null;
        try
        {
            foreach (var raw in File.ReadLines(path).Take(60))
            {
                var line = raw.Trim();
                if (line.StartsWith("// ==/WindhawkMod==", StringComparison.Ordinal))
                {
                    break;
                }

                if (!line.StartsWith("// @", StringComparison.Ordinal))
                {
                    continue;
                }

                // "// @name            Taskbar Dock Animation" -> key "name", value "Taskbar Dock Animation".
                var body = line[4..].Trim();
                int split = body.IndexOfAny(new[] { ' ', '\t' });
                if (split < 0)
                {
                    continue;
                }

                var key = body[..split].Trim();
                var value = body[(split + 1)..].Trim();
                switch (key)
                {
                    case "id": id = value; break;
                    case "name": name = value; break;
                    case "description": description = value; break;
                    case "version": version = value; break;
                    case "author": author = value; break;
                }
            }
        }
        catch
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new ModInfo
        {
            Id = id ?? Path.GetFileNameWithoutExtension(path),
            Name = name,
            Description = description ?? string.Empty,
            Version = version ?? string.Empty,
            Author = author ?? string.Empty,
            FileName = Path.GetFileName(path)
        };
    }

    /// <summary>Copies the mod file to the user's Downloads folder. Returns the destination path, or null on failure.</summary>
    public static string? Export(ModInfo mod)
    {
        try
        {
            var source = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "Mods", mod.FileName);
            if (!File.Exists(source))
            {
                return null;
            }

            var downloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            Directory.CreateDirectory(downloads);
            var dest = Path.Combine(downloads, mod.FileName);
            File.Copy(source, dest, overwrite: true);
            return dest;
        }
        catch
        {
            return null;
        }
    }
}
