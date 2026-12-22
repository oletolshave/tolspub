using System.Diagnostics.CodeAnalysis;

namespace Tols.Storage;

public readonly struct FileIdent : IEquatable<FileIdent>, IComparable<FileIdent>
{
    public FileIdent(IReadOnlyCollection<PathElem> path, PathElem name)
    {
        Path = path;
        Name = name;
    }

    public IReadOnlyCollection<PathElem> Path { get; }
    public PathElem Name { get; }

    public override string ToString() => Path.Count == 0
        ? Name.ToString()
        : string.Join('/', Path.Append(Name).Select(p => p.ToString()));

    public override int GetHashCode()
    {
        if (Path.Count == 0)
            return Name.GetHashCode();

        throw new NotImplementedException();
    }

    public readonly bool Equals(FileIdent other)
    {
        if (!Path.SequenceEqual(other.Path))
            return false;

        return Name == other.Name;
    }

    public override bool Equals([NotNullWhen(true)] object? obj)
    {
        return obj is FileIdent other && Equals(other);
    }

    public readonly int CompareTo(FileIdent other)
    {
        throw new NotImplementedException();
    }

    public static bool operator ==(FileIdent left, FileIdent right) => left.Equals(right);
    public static bool operator !=(FileIdent left, FileIdent right) => !left.Equals(right);

    public static bool operator <(FileIdent left, FileIdent right)
    {
        return left.CompareTo(right) < 0;
    }

    public static bool operator <=(FileIdent left, FileIdent right)
    {
        return left.CompareTo(right) <= 0;
    }

    public static bool operator >(FileIdent left, FileIdent right)
    {
        return left.CompareTo(right) > 0;
    }

    public static bool operator >=(FileIdent left, FileIdent right)
    {
        return left.CompareTo(right) >= 0;
    }
}
