#nullable disable

using VocaDb.Model.Database.Repositories;
using VocaDb.Model.Domain.Albums;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Songs;
using VocaDb.Model.Domain.Tags;
using VocaDb.Model.Domain.Users;
using VocaDb.Model.Service;
using VocaDb.Model.Service.QueryableExtensions;
using VocaDb.Model.Service.Search;
using VocaDb.Model.Service.Search.Artists;
using VocaDb.Tests.TestSupport;

namespace VocaDb.Tests.DatabaseTests.Search;

/// <summary>
/// Name search ignores case, kana type and width on every database.
/// </summary>
[TestClass]
public class NameSearchDatabaseTests
{
	private readonly DatabaseTestContext<IDatabaseContext> _context = new();

	private TestDatabase Db => TestContainerManager.TestDatabase;

	private int Count<T>(Func<IQueryable<T>, IQueryable<T>> filter) where T : class, Model.Domain.IDatabaseObject =>
		_context.RunTest(ctx => filter(ctx.Query<T>()).Count());

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("junk", NameMatchMode.Exact, 1)]
	[DataRow("ＪＵＮＫ", NameMatchMode.Exact, 1)]
	[DataRow("JUNK", NameMatchMode.StartsWith, 2)]
	[DataRow("uNk", NameMatchMode.Partial, 2)]
	[DataRow("ｊｕｎｋｙ", NameMatchMode.Words, 1)]
	public void EntryName(string query, NameMatchMode matchMode, int expected)
	{
		var textQuery = SearchTextQuery.Create(query, matchMode);

		Count<Model.Domain.Artists.Artist>(q => q.WhereHasNameGeneric<Model.Domain.Artists.Artist, Model.Domain.Artists.ArtistName>(textQuery))
			.Should().Be(expected, "entry query");
		Count<Model.Domain.Artists.ArtistName>(q => q.WhereEntryNameIs(textQuery))
			.Should().Be(expected * 3, "one name per language");
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("ミク誕生祭", NameMatchMode.Exact)]
	[DataRow("みく誕生祭", NameMatchMode.Exact)]
	[DataRow("ﾐｸ誕", NameMatchMode.StartsWith)]
	public void EntryNameKana(string query, NameMatchMode matchMode)
	{
		Count<Model.Domain.ReleaseEvents.ReleaseEvent>(q => q.WhereHasName(SearchTextQuery.Create(query, matchMode)))
			.Should().Be(1);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("junk", NameMatchMode.Exact, 2)]
	[DataRow("JUN", NameMatchMode.StartsWith, 3)]
	[DataRow("ｊｕｎｋ", NameMatchMode.Partial, 3)]
	public void ArtistLinkName(string query, NameMatchMode matchMode, int expected)
	{
		Count<ArtistForSong>(q => q.WhereArtistHasName(ArtistSearchTextQuery.Create(query, matchMode)))
			.Should().Be(expected);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("re:package", NameMatchMode.Exact, 1)]
	[DataRow("RE:", NameMatchMode.StartsWith, 3)]
	[DataRow("ｍｉｋｕｓ", NameMatchMode.Partial, 1)]
	public void AlbumCollectionName(string query, NameMatchMode matchMode, int expected)
	{
		Count<AlbumForUser>(q => q.WhereHasName(SearchTextQuery.Create(query, matchMode)))
			.Should().Be(expected);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("tears", NameMatchMode.Exact, 1)]
	[DataRow("ＴＥＡＲＳ", NameMatchMode.StartsWith, 2)]
	[DataRow("eArS", NameMatchMode.Partial, 3)]
	public void SongListSongName(string query, NameMatchMode matchMode, int expected)
	{
		var result = _context.RunTest(ctx =>
		{
			var list = new SongList("Tears", ctx.Load<User>(Db.UserWithEditPermissions.Id));
			ctx.Save(list);

			foreach (var song in new[] { Db.Song2, Db.Song3, Db.Song6 })
				ctx.Save(list.AddSong(ctx.Load<Song>(song.Id), 1, string.Empty));

			return ctx.Query<SongInList>().WhereSongHasName(SearchTextQuery.Create(query, matchMode), includeDescription: false).Count();
		});

		result.Should().Be(expected);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("みくのうた", NameMatchMode.Exact)]
	[DataRow("ﾐｸ", NameMatchMode.StartsWith)]
	[DataRow("ウタ", NameMatchMode.Partial)]
	[DataRow("うた ミク", NameMatchMode.Words)]
	public void SongListName(string query, NameMatchMode matchMode)
	{
		var result = _context.RunTest(ctx =>
		{
			ctx.Save(new SongList("ミクのウタ", ctx.Load<User>(Db.UserWithEditPermissions.Id)));

			return ctx.Query<SongList>().WhereHasName(SearchTextQuery.Create(query, matchMode)).Count();
		});

		result.Should().Be(1);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("Trailing ")]
	[DataRow("Trailing　")]
	public void TrailingSpaceInName(string name)
	{
		var result = _context.RunTest(ctx =>
		{
			ctx.Save(new SongList(name, ctx.Load<User>(Db.UserWithEditPermissions.Id)));

			return ctx.Query<SongList>().WhereHasName(SearchTextQuery.Create("trailing", NameMatchMode.Exact)).Count();
		});

		result.Should().Be(1);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("Electronic")]
	[DataRow("ＥＬＥＣＴＲＯＮＩＣ")]
	public void TagName(string tagName)
	{
		Count<Song>(q => q.WhereHasTag(tagName)).Should().Be(1, "tag filter");
		Count<SongTagUsage>(q => q.Where(u => u.Entry.Id == Db.Song.Id)).Should().Be(1);
		Count<Tag>(q => q.WhereHasName(tagName)).Should().Be(1, "tag lookup");
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("genres", NameMatchMode.Exact)]
	[DataRow("ＧＥＮ", NameMatchMode.StartsWith)]
	[DataRow("nRe", NameMatchMode.Partial)]
	public void TagCategoryName(string query, NameMatchMode matchMode)
	{
		var result = _context.RunTest(ctx =>
		{
			ctx.Save(new Tag("vocarock", "Genres"));

			return ctx.Query<Tag>().WhereHasCategoryName(SearchTextQuery.Create(query, matchMode)).Count();
		});

		result.Should().Be(1);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void TagSearchColumnsFollowRenames()
	{
		var result = _context.RunTest(ctx =>
		{
			var tag = ctx.Load<Tag>(Db.Tag.Id);
			tag.Names.Names.Single().Value = "Ｅｌｅｃｔｒｏ";
			tag.Names.UpdateSortNames();
			tag.CategoryName = "ジャンル";
			ctx.Update(tag);
			ctx.Flush();

			return ctx.Query<Tag>()
				.Where(t => t.EnglishNameSearchValue == "ELECTRO" && t.CategoryNameSearchValue == "ジャンル")
				.Count();
		});

		result.Should().Be(1);
	}
}
