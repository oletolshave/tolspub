namespace Tols.Storage.Tests;

[Trait("Type", "Unittest")]
public class PathElemTests
{
    private static readonly string[] ValidFileNames = [
        "a",
        "a-b",
        "a.bin",
        "some-longer-name.bin",
        "some-longer-name-v2.bin",
        "abcdefghijklmnopqrstuvwxyz-0123456789.bin",
        "abc.def.xyz",
        "e7c10188-38da-4b0e-8194-eb3d75793804"
    ];

    private static readonly string[] InvalidFileNames = [
        "A",
        "a ",
        " a",
        "a b",
        "a.BIN",
        ".",
        "-a",
        "a--b",
        "c-",
        "",
        " ",
        "a/b",
        "a_b",
        "a,b",
        "a;b",
        "a:b",
        "a'",
        "a*b",
        "a\\b",
        "a?b",
        "a@b",
        "a.b-n"
    ];

    public static TheoryData<string> ValidFileNamesParams
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var n in ValidFileNames)
                data.Add(n);
            return data;
        }
    }

    public static TheoryData<string> InvalidFileNamesParams
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var n in InvalidFileNames)
                data.Add(n);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(ValidFileNamesParams))]
    public void ItCanConstructAPathFromAValidName(string name)
    {
        var sut = new PathElem(name);               

        Assert.Equal(name, sut.Name);
        Assert.Equal(name, sut.ToString());
    }

    [Theory]
    [MemberData(nameof(ValidFileNamesParams))]
    public void ItAssertsValidFileNamesAsValid(string name)
    {
        var isValid = PathElem.IsValidName(name);

        Assert.True(isValid);
    }

    [Theory]
    [MemberData(nameof(InvalidFileNamesParams))]
    public void ItReportsInvalidFileNames(string name)
    {
        var isValid = PathElem.IsValidName(name);

        Assert.False(isValid);
    }

    [Theory]
    [MemberData(nameof(InvalidFileNamesParams))]
    public void ItThrowsWhenAttemptingToConstuctPathFromInvalidFileName(string name)
    {
        Assert.Throws<ArgumentException>(() => new PathElem(name));
    }
}
