using Autofac;
using NHibernate;
using NHibernate.Linq;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Songs;
using VocaDb.Tests.TestSupport;

namespace VocaDb.Tests.DatabaseTests;

/// <summary>
/// Tests commit their changes. The database must be back in its seeded state after each test.
/// </summary>
[TestClass]
public class DatabaseIsolationTests
{
	private readonly DatabaseTestContext _context = new();
	private static ISessionFactory SessionFactory => TestContainerManager.Container.Resolve<ISessionFactory>();
	private static TestDatabase Db => TestContainerManager.TestDatabase;

	private static int CountSongs()
	{
		using var session = SessionFactory.OpenSession();
		return session.Query<Song>().Count();
	}

	private static void SaveSong(string name)
	{
		using var session = SessionFactory.OpenSession();
		using var tx = session.BeginTransaction();
		session.Save(new Song(new LocalizedString(name, ContentLanguageSelection.English)) { CreateDate = DateTime.Now });
		tx.Commit();
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void RunTest_CommittedChangesAreRemoved()
	{
		var seededCount = CountSongs();
		var seededSongId = Db.Song.Id;

		_context.RunTest(ctx =>
		{
			SaveSong("Isolation test");
			CountSongs().Should().Be(seededCount + 1, "Song is committed during the test");
		});

		CountSongs().Should().Be(seededCount, "Song was removed after the test");
		Db.Song.Id.Should().Be(seededSongId, "Seeding again gives the same ids");

		using var session = SessionFactory.OpenSession();
		var song = session.Get<Song>(Db.Song.Id);
		song.Should().NotBeNull("Seed data is back");
		song.DefaultName.Should().Be(Db.Song.DefaultName);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public async Task RunTestAsync_FailingTest_StillRemovesChanges()
	{
		var seededCount = CountSongs();

		var act = () => _context.RunTestAsync(async ctx =>
		{
			SaveSong("Isolation test failure");
			await Task.CompletedTask;
			throw new InvalidOperationException("Test failure");
		});

		await act.Should().ThrowAsync<InvalidOperationException>();
		CountSongs().Should().Be(seededCount, "Song was removed although the test threw");
	}
}
