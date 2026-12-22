using System.Diagnostics.CodeAnalysis;

namespace Tols.Storage;

public readonly struct ETag : IEquatable<ETag>
{
    public ETag(string tagValue)
    {
        if (string.IsNullOrEmpty(tagValue))
            throw new ArgumentNullException(tagValue);

        TagValue = tagValue;
    }

    public string TagValue { get; }


    public override string ToString() => TagValue;

    public override int GetHashCode()
    {
        return TagValue.GetHashCode();
    }

    public readonly bool Equals(ETag other)
    {
        return TagValue == other.TagValue;
    }

    public override bool Equals([NotNullWhen(true)] object? obj)
    {
        return obj is ETag other && Equals(other);
    }


    public static bool operator ==(ETag left, ETag right) => left.Equals(right);
    public static bool operator !=(ETag left, ETag right) => !left.Equals(right);
}
