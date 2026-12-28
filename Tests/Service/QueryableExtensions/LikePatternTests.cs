using VocaDb.Model.Service.QueryableExtensions;

namespace VocaDb.Tests.Service.QueryableExtensions;

/// <summary>
/// Tests for <see cref="LikePattern"/> and the in-memory <see cref="SqlMethods.Like"/>.
/// </summary>
[TestClass]
public class LikePatternTests
{
	private static bool Like(string value, string pattern) => SqlMethods.Like(value, pattern, LikePattern.EscapeCharacter);

	[TestMethod]
	public void Escape()
	{
		LikePattern.Escape(@"a\b%c_d[e]f").Should().Be(@"a\\b\%c\_d\[e]f");
	}

	[TestMethod]
	public void StartsWith()
	{
		LikePattern.StartsWith("100%").Should().Be(@"100\%%");
	}

	[TestMethod]
	public void Contains()
	{
		LikePattern.Contains("a_b").Should().Be(@"%a\_b%");
	}

	[TestMethod]
	[DataRow("[SNDI RMX] alone", "[SNDI", true)]
	[DataRow("SNDI RMX", "[SNDI", false)]
	[DataRow("100% Miku", "100%", true)]
	[DataRow("1000 Miku", "100%", false)]
	[DataRow("a_b", "a_b", true)]
	[DataRow("axb", "a_b", false)]
	[DataRow(@"C:\Music", @"C:\", true)]
	[DataRow("Miku", "Mi", true)]
	[DataRow("Miku", "ku", false)]
	public void Like_StartsWith(string value, string text, bool expected)
	{
		Like(value, LikePattern.StartsWith(text)).Should().Be(expected);
	}

	[TestMethod]
	[DataRow("alone [SNDI RMX]", "[SNDI RMX]", true)]
	[DataRow("Miku 100%", "0%", true)]
	[DataRow("Miku 1000", "0%", false)]
	[DataRow("Miku\nLuka", "u\nL", true)]
	public void Like_Contains(string value, string text, bool expected)
	{
		Like(value, LikePattern.Contains(text)).Should().Be(expected);
	}

	[TestMethod]
	public void Like_Wildcards()
	{
		Like("Miku", "M_k%").Should().BeTrue();
		Like("Miku", "M_k").Should().BeFalse();
	}

	[TestMethod]
	public void Like_TrailingNewline()
	{
		Like("Miku\n", "Miku").Should().BeFalse();
		Like("Miku\n", "Miku_").Should().BeTrue();
	}

	[TestMethod]
	public void Like_Null()
	{
		SqlMethods.Like(null, "%", LikePattern.EscapeCharacter).Should().BeFalse();
	}
}
