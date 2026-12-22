using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Tols.Storage;

public readonly partial struct PathElem : IEquatable<PathElem>, IComparable<PathElem>
{
    public PathElem(string name)
    {
        if (! IsValidName(name))
            throw new ArgumentException($"Invalid path element name: '{name}'", nameof(name));

        Name = name;
    }

    public string Name { get; }

    public static bool IsValidName(string name)
    {
        if (name is null)
            return false;

        return FileNameRegex().IsMatch(name);
    }

    public override string ToString() => Name;

    public override int GetHashCode()
    {
        return Name.GetHashCode();
    }

    [GeneratedRegex(@"^[a-z0-9]+([-][a-z0-9]+)*(\.[a-z0-9]+)*$")]
    private static partial Regex FileNameRegex();

    public readonly bool Equals(PathElem other)
    {
        return Name == other.Name;
    }

    public override bool Equals([NotNullWhen(true)] object? obj)
    {
        return obj is PathElem other && Equals(other);
    }

    public readonly int CompareTo(PathElem other)
    {
        return string.Compare(Name, other.Name, StringComparison.Ordinal);
    }

    public static bool operator ==(PathElem left, PathElem right) => left.Equals(right);
    public static bool operator !=(PathElem left, PathElem right) => !left.Equals(right);

    public static bool operator <(PathElem left, PathElem right)
    {
        return left.CompareTo(right) < 0;
    }

    public static bool operator <=(PathElem left, PathElem right)
    {
        return left.CompareTo(right) <= 0;
    }

    public static bool operator >(PathElem left, PathElem right)
    {
        return left.CompareTo(right) > 0;
    }

    public static bool operator >=(PathElem left, PathElem right)
    {
        return left.CompareTo(right) >= 0;
    }
}