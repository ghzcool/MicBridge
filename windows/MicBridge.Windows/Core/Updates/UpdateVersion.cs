using System.Globalization;

namespace MicBridge.Core.Updates;

/// <summary>Версия релиза/приложения MAJOR.MINOR.PATCH; ведущая v и суффикс после '-' допускаются.</summary>
public readonly record struct UpdateVersion(int Major, int Minor, int Patch) : IComparable<UpdateVersion>
{
    public static bool TryParse(string? text, out UpdateVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        string s = text.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(1);
        int dash = s.IndexOf('-');
        if (dash >= 0)
            s = s.Substring(0, dash);
        if (s.Length == 0)
            return false;

        string[] parts = s.Split('.');
        if (parts.Length != 3)
            return false;
        int[] values = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (parts[i].Length == 0 || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
                return false;
        }
        version = new UpdateVersion(values[0], values[1], values[2]);
        return true;
    }

    public static UpdateVersion Parse(string? text)
    {
        if (!TryParse(text, out var version))
            throw new FormatException($"Invalid version: '{text}'");
        return version;
    }

    public int CompareTo(UpdateVersion other)
    {
        int c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        if (c != 0) return c;
        return Patch.CompareTo(other.Patch);
    }

    public bool IsNewerThan(UpdateVersion other) => CompareTo(other) > 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}
