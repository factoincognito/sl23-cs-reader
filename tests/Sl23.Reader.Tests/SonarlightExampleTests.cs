using System.Security.Cryptography;

namespace Sl23.Reader.Tests;

/// <summary>
/// The analyser on real files: the two public example recordings of sonarlight (design 7.2 and 9).
/// The first 40 frames of each are in <c>TestData/sonarlight/</c> and are read in every run. The
/// whole files are not in the repository: their tests run when the environment variable
/// <see cref="ExamplesFolderVariable"/> names a folder that holds them, and are skipped otherwise.
/// </summary>
public class SonarlightExampleTests
{
    /// <summary>The environment variable that names the folder with the two whole example files.</summary>
    public const string ExamplesFolderVariable = "SL23_SONARLIGHT_EXAMPLES";

    private const string Sl2Example = "example_sl2_file.sl2";
    private const string Sl3Example = "example_sl3_file.sl3";
    private const string Sl2ExampleSha256 = "126553ff01a460384d8dab1a4d5ef13e27f9040618ff9bd841ce9f1149385d08";
    private const string Sl3ExampleSha256 = "8208d90733bd0487f1a9417398cb85d433f184a4539f703778ba5d8fd2efe285";

    private const string Sl2Excerpt = "example_sl2_file.first-40-frames.sl2";
    private const string Sl3Excerpt = "example_sl3_file.first-40-frames.sl3";
    private const string Sl2ExcerptSha256 = "44ea9efdfc996e5232b0568b2cf120fb22b718914ccfa62efc6d0efc6292ab53";
    private const string Sl3ExcerptSha256 = "59786cefee9b8ab52743ebcc3c12989d4ec129774ef3305a8406a5fa38d05686";

    private static string ExcerptPath(string name) => Path.Combine(AppContext.BaseDirectory, "TestData", "sonarlight", name);

    private static string Sha256Of(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static FileInventory Read(string path)
    {
        var report = FileAnalyser.Analyse(path);
        Assert.Equal(FileProblem.None, report.Problem);
        Assert.NotNull(report.Inventory);
        return report.Inventory;
    }

    private static FileInventory ReadWholeExample(string name, string sha256)
    {
        var path = LocateWholeExample(Environment.GetEnvironmentVariable(ExamplesFolderVariable), name, sha256);
        if (path is null)
        {
            Assert.Skip($"The whole sonarlight example files are not in the repository. Set {ExamplesFolderVariable} to a folder that holds {Sl2Example} and {Sl3Example} to run this test.");
        }

        return Read(path);
    }

    /// <summary>
    /// The path of the whole example file <paramref name="name"/> in the folder that
    /// <see cref="ExamplesFolderVariable"/> holds as <paramref name="folder"/>, or null when the variable is not set
    /// or holds only white space.
    /// A set variable whose folder lacks the file, or whose file is not the pinned one, fails the test.
    /// </summary>
    internal static string? LocateWholeExample(string? folder, string name, string sha256)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        var path = Path.Combine(folder, name);
        Assert.True(File.Exists(path), $"{ExamplesFolderVariable} is set, but its folder does not hold {name}.");
        var actual = Sha256Of(path);
        if (actual != sha256)
        {
            Assert.Fail($"{name} in {ExamplesFolderVariable} is not the pinned example file: its SHA-256 is {actual}, expected {sha256}.");
        }

        return path;
    }

    /// <summary>Asserts that the 128-byte SL3 headers are on channels 7 and 8 only, and every other channel has 168-byte ones.</summary>
    internal static void AssertShortHeadersOnChannels7And8Only(FileInventory inventory) =>
        Assert.All(inventory.Channels, channel =>
        {
            var expected = channel.ChannelId is 7 or 8 ? 128 : 168;
            Assert.Equal(new Dictionary<long, long> { [expected] = channel.FrameCount }, channel.HeaderSizes);
        });

    private static Dictionary<ushort, long> FramesPerChannel(FileInventory inventory) =>
        inventory.Channels.ToDictionary(channel => channel.ChannelId, channel => channel.FrameCount);

    private static void AssertFramingHolds(FileInventory inventory)
    {
        Assert.Null(inventory.Break);
        Assert.Equal(inventory.FrameCount, inventory.Checks[1].Passed);
        Assert.Equal(inventory.FrameCount, inventory.Checks[2].Passed);
        Assert.Equal(inventory.FrameCount, inventory.Checks[3].Passed);
        Assert.Equal(1, inventory.Checks[4].Passed);
        for (var check = 1; check <= 4; check++)
        {
            Assert.Equal(0, inventory.Checks[check].Failed);
        }
    }

    [Theory]
    [InlineData(Sl2Excerpt, 82_608, Sl2ExcerptSha256)]
    [InlineData(Sl3Excerpt, 82_768, Sl3ExcerptSha256)]
    public void AnExcerptInTheRepositoryIsByteForByteTheStartOfItsExampleFile(string name, long size, string sha256)
    {
        var path = ExcerptPath(name);

        Assert.Equal(size, new FileInfo(path).Length);
        Assert.Equal(sha256, Sha256Of(path));
    }

    [Fact]
    public void TheSl2ExcerptHoldsFortyFramesInTheOneSl2Layout()
    {
        var inventory = Read(ExcerptPath(Sl2Excerpt));

        Assert.Equal(FileFormat.Sl2, inventory.Header.Format);
        Assert.Equal(82_608, inventory.FileSize);
        Assert.Equal(40, inventory.FrameCount);
        Assert.Equal(new Dictionary<long, long> { [144] = 40 }, inventory.Layouts);
        Assert.Equal(new Dictionary<ushort, long> { [0] = 5, [1] = 5, [2] = 5, [5] = 5, [10] = 10, [11] = 10 }, FramesPerChannel(inventory));
        AssertFramingHolds(inventory);
    }

    [Fact]
    public void TheSl3ExcerptHoldsTwentyFramesOfEachOfItsTwoHeaderSizes()
    {
        var inventory = Read(ExcerptPath(Sl3Excerpt));

        Assert.Equal(FileFormat.Sl3, inventory.Header.Format);
        Assert.Equal(82_768, inventory.FileSize);
        Assert.Equal(40, inventory.FrameCount);
        Assert.Equal(new Dictionary<long, long> { [128] = 20, [168] = 20 }, inventory.Layouts);
        Assert.Equal(new Dictionary<ushort, long> { [0] = 5, [1] = 5, [2] = 5, [5] = 5, [7] = 10, [8] = 10 }, FramesPerChannel(inventory));
        AssertFramingHolds(inventory);
    }

    [Fact]
    public void TheSl3ExcerptHasItsShortHeadersOnChannels7And8Only()
    {
        AssertShortHeadersOnChannels7And8Only(Read(ExcerptPath(Sl3Excerpt)));
    }

    [Fact]
    public void TheWholeSl2ExampleHolds10304Frames()
    {
        var inventory = ReadWholeExample(Sl2Example, Sl2ExampleSha256);

        Assert.Equal(FileFormat.Sl2, inventory.Header.Format);
        Assert.Equal(10_304, inventory.FrameCount);
        Assert.Equal(new Dictionary<long, long> { [144] = 10_304 }, inventory.Layouts);
        Assert.Equal(new Dictionary<ushort, long> { [0] = 1_288, [1] = 1_288, [2] = 1_288, [5] = 1_288, [10] = 2_576, [11] = 2_576 }, FramesPerChannel(inventory));
        AssertFramingHolds(inventory);
    }

    [Fact]
    public void TheWholeSl3ExampleHolds10250FramesOfWhich5124HaveA128ByteHeaderAnd5126A168ByteOne()
    {
        var inventory = ReadWholeExample(Sl3Example, Sl3ExampleSha256);

        Assert.Equal(FileFormat.Sl3, inventory.Header.Format);
        Assert.Equal(10_250, inventory.FrameCount);
        Assert.Equal(new Dictionary<long, long> { [128] = 5_124, [168] = 5_126 }, inventory.Layouts);
        Assert.Equal(new Dictionary<ushort, long> { [0] = 1_281, [1] = 1_281, [2] = 1_282, [5] = 1_282, [7] = 2_562, [8] = 2_562 }, FramesPerChannel(inventory));
        AssertShortHeadersOnChannels7And8Only(inventory);
        AssertFramingHolds(inventory);
    }
}

/// <summary>
/// The checks behind the whole-file example tests, run on small files: what an unset, white-space-only,
/// wrong or right <see cref="SonarlightExampleTests.ExamplesFolderVariable"/> does, what a hash mismatch says,
/// and which header placements the assertion on channels 7 and 8 accepts.
/// </summary>
public sealed class SonarlightExampleHelperTests : IDisposable
{
    private const string FileName = "example_small.sl2";

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("sl23-examples-");

    public void Dispose() => folder.Delete(recursive: true);

    private static string HashOf(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static FileInventory Sl3Inventory(params (ushort Channel, int HeaderSize)[] frames)
    {
        var built = new List<Sl3Frame>();
        var previous = 0;
        foreach (var (channel, headerSize) in frames)
        {
            built.Add(new Sl3Frame { Channel = channel, HeaderSize = headerSize, PreviousFrameSize = (ushort)previous });
            previous = headerSize;
        }

        using var stream = new MemoryStream(Sl3File.Build([.. built], trailing: 0));
        var inventory = FileAnalyser.Analyse(stream, "built.sl3").Inventory;
        Assert.NotNull(inventory);
        Assert.Null(inventory.Break);
        Assert.Equal(frames.Length, inventory.FrameCount);
        return inventory;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t")]
    [InlineData(" \t\r\n ")]
    public void AnExamplesFolderThatIsNotSetOrOnlyWhiteSpaceCountsAsNotSet(string? value)
    {
        Assert.Null(SonarlightExampleTests.LocateWholeExample(value, FileName, HashOf([1, 2, 3])));
    }

    [Fact]
    public void AFolderThatHoldsTheFileWithTheRightHashGivesItsPath()
    {
        byte[] bytes = [1, 2, 3, 4];
        File.WriteAllBytes(Path.Combine(folder.FullName, FileName), bytes);

        var path = SonarlightExampleTests.LocateWholeExample(folder.FullName, FileName, HashOf(bytes));

        Assert.Equal(Path.Combine(folder.FullName, FileName), path);
    }

    [Fact]
    public void AFolderThatLacksTheFileFailsAndNamesTheVariableAndTheFile()
    {
        var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => SonarlightExampleTests.LocateWholeExample(folder.FullName, FileName, HashOf([1])));

        Assert.Contains(SonarlightExampleTests.ExamplesFolderVariable, failure.Message, StringComparison.Ordinal);
        Assert.Contains(FileName, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AHashMismatchFailsAndNamesTheFileAndBothHashes()
    {
        byte[] bytes = [1, 2, 3, 4];
        File.WriteAllBytes(Path.Combine(folder.FullName, FileName), bytes);
        var expected = HashOf([9, 9, 9]);

        var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => SonarlightExampleTests.LocateWholeExample(folder.FullName, FileName, expected));

        Assert.Contains(FileName, failure.Message, StringComparison.Ordinal);
        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
        Assert.Contains(HashOf(bytes), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ShortHeadersOnChannels7And8WithLongOnesElsewhereAreAccepted()
    {
        var inventory = Sl3Inventory((0, 168), (7, 128), (8, 128), (7, 128), (5, 168));

        SonarlightExampleTests.AssertShortHeadersOnChannels7And8Only(inventory);
    }

    [Theory]
    [InlineData(5, 128)]
    [InlineData(0, 128)]
    [InlineData(7, 168)]
    [InlineData(8, 168)]
    public void AHeaderOfTheWrongSizeOnAChannelIsRejected(ushort channel, int headerSize)
    {
        var inventory = Sl3Inventory((0, 168), (7, 128), (8, 128), (channel, headerSize));

        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => SonarlightExampleTests.AssertShortHeadersOnChannels7And8Only(inventory));
    }

    [Fact]
    public void ChannelsThatHaveBothHeaderSizesAreRejected()
    {
        var inventory = Sl3Inventory((7, 128), (7, 168), (8, 128), (0, 168));

        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => SonarlightExampleTests.AssertShortHeadersOnChannels7And8Only(inventory));
    }
}
