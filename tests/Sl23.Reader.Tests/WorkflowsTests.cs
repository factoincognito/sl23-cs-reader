using System.Text.RegularExpressions;

namespace Sl23.Reader.Tests;

/// <summary>
/// What the flow of a pull request asks for (the claim, the description, the review, the changelog line) is checked at
/// the merge by the product office's <c>tools/pr/merge-pr.sh</c>, so no workflow here reminds anyone of it on a pull
/// request (product-office PO-242).
/// </summary>
public partial class WorkflowsTests
{
    /// <summary>The folder of the workflows, below the folder above the test program that holds the solution.</summary>
    private static string WorkflowsFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Project.slnx")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        return Path.Combine(folder.FullName, ".github", "workflows");
    }

    /// <summary>
    /// A line that asks for the right to write to pull requests or issues, which a comment needs, at the top of a
    /// workflow or in one of its jobs. A line that is commented out asks for nothing.
    /// </summary>
    [GeneratedRegex(
        """^[^#\n]*(?:\b(?:pull-requests|issues)["']?\s*:\s*["']?write\b|\bpermissions["']?\s*:(?:\s|#[^\n]*\n)*["']?write-all\b)""",
        RegexOptions.Multiline)]
    private static partial Regex AsksToComment();

    [Fact]
    public void NoWorkflowAsksForTheRightToCommentOnAPullRequest()
    {
        var files = Directory.GetFiles(WorkflowsFolder());
        var asking = files.Where(file => AsksToComment().IsMatch(File.ReadAllText(file)));

        Assert.Contains("ci.yml", files.Select(Path.GetFileName));
        Assert.Empty(asking.Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("    permissions:\n      pull-requests: write\n")]
    [InlineData("permissions: { issues: write }\n")]
    [InlineData("permissions:\n  \"pull-requests\" : \"write\"\n")]
    [InlineData("permissions: write-all\n")]
    [InlineData("permissions: # all of them\n  # for now\n  write-all\n")]
    public void ATextThatAsksForTheRightIsSeen(string text)
    {
        Assert.Matches(AsksToComment(), text);
    }

    [Theory]
    [InlineData("permissions:\n  pull-requests: read\n  contents: write\n")]
    [InlineData("permissions: read-all\n")]
    [InlineData("# permissions: write-all\n")]
    public void ATextThatDoesNotAskForTheRightIsNotTakenForIt(string text)
    {
        Assert.DoesNotMatch(AsksToComment(), text);
    }
}
