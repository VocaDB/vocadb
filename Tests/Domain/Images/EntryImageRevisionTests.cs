using VocaDb.Model.Domain.Images;

namespace VocaDb.Tests.Domain.Images;

[TestClass]
public class EntryImageRevisionTests
{
	[TestMethod]
	public void Next_NoPicture()
	{
		EntryImageRevision.Next(version: 0, currentRevision: null, hasPicture: false).Should().Be(0);
		EntryImageRevision.Next(version: 7, currentRevision: null, hasPicture: false).Should().Be(7);
	}

	[TestMethod]
	public void Next_PictureWithoutRevision()
	{
		EntryImageRevision.Next(version: 0, currentRevision: null, hasPicture: true).Should().Be(1);
		EntryImageRevision.Next(version: 5, currentRevision: null, hasPicture: true).Should().Be(5);
	}

	[TestMethod]
	public void Next_PictureWithRevision()
	{
		EntryImageRevision.Next(version: 5, currentRevision: 3, hasPicture: true).Should().Be(5);
		EntryImageRevision.Next(version: 0, currentRevision: 3, hasPicture: true).Should().Be(4);
		EntryImageRevision.Next(version: 3, currentRevision: 3, hasPicture: true).Should().Be(4);
	}
}
