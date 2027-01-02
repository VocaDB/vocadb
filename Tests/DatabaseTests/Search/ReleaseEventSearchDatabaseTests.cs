#nullable disable

using VocaDb.Model.Database.Repositories;
using VocaDb.Model.DataContracts.ReleaseEvents;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.ReleaseEvents;
using VocaDb.Model.Service.Search;
using VocaDb.Tests.TestData;
using VocaDb.Tests.TestSupport;

namespace VocaDb.Tests.DatabaseTests.Search;

/// <summary>
/// Database tests for <see cref="ReleaseEventSearch"/>.
/// </summary>
[TestClass]
public class ReleaseEventSearchDatabaseTests
{
	private readonly DatabaseTestContext<IDatabaseContext> _context = new();

	private static TestDatabase Db => TestContainerManager.TestDatabase;

	private ReleaseEventFindResultContract Find(string query, Action<IDatabaseContext> arrange = null)
	{
		return _context.RunTest(ctx =>
		{
			arrange?.Invoke(ctx);
			ctx.Flush();
			return new ReleaseEventSearch(ctx).Find(query, ContentLanguagePreference.English);
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("MIKU'S BIRTHDAY")]
	[DataRow("みく誕生祭")]
	[DataRow("ﾐｸ誕生")]
	[DataRow("The miku's birthday 39")]
	public void Name(string query)
	{
		Find(query).EventId.Should().Be(Db.ReleaseEvent.Id);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("COMIKET39")]
	[DataRow("ｃｏｍｉｋｅｔ ３９")]
	[DataRow("miket 39")]
	public void SeriesAndNumber(string query)
	{
		Find(query).EventId.Should().Be(Db.ReleaseEvent2.Id);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void SeriesSuffix()
	{
		var id = 0;

		var result = Find("COMIKET40 SPRING", ctx =>
			id = ctx.Save(CreateEntry.SeriesEvent(ctx.Load<ReleaseEventSeries>(Db.ReleaseEventSeries.Id), 40, "Spring")).Id);

		result.EventId.Should().Be(id);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void NewEventInSeries()
	{
		var result = Find("cOMIKET 85 Winter");

		result.IsKnownEvent.Should().BeFalse();
		result.Series.Id.Should().Be(Db.ReleaseEventSeries.Id);
		result.SeriesNumber.Should().Be(85);
		result.SeriesSuffix.Should().Be("Winter", "the suffix is kept as written");
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("mik_'s")]
	[DataRow("M%day")]
	[DataRow("[m]iku")]
	public void NoWildcardsInQuery(string query)
	{
		Find(query).IsKnownEvent.Should().BeFalse();
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void NoPartialMatchForDeletedEvent()
	{
		var result = Find("Vocaloid Festa 10", ctx =>
		{
			var deleted = CreateEntry.ReleaseEvent("0");
			deleted.Deleted = true;
			ctx.Save(deleted);
		});

		result.IsKnownEvent.Should().BeFalse();
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void NoWildcardsInStoredNames()
	{
		Find("Vocaloid Festa", ctx => ctx.Save(CreateEntry.ReleaseEvent("V%a")))
			.IsKnownEvent.Should().BeFalse();
	}
}
