using Autofac;
using NHibernate;
using VocaDb.Model.Domain.Albums;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Songs;
using VocaDb.Model.Domain.Users;
using VocaDb.Model.Service;
using VocaDb.Model.Service.Security;
using VocaDb.Tests.TestData;
using VocaDb.Tests.TestSupport;

namespace VocaDb.Tests.DatabaseTests.Mapping;

/// <summary>
/// Checks mapping details that depend on the database provider: the raw "order by" fragments of collections
/// the hit timestamp and the decimal rating columns.
/// The data is saved in an uncommitted transaction and read back through a new session cache.
/// </summary>
[TestClass]
public class MappingDatabaseTests
{
	private static ISessionFactory SessionFactory => TestContainerManager.Container.Resolve<ISessionFactory>();

	private static void RunRolledBack(Func<ISession, Action> arrangeThenAssert)
	{
		using var session = SessionFactory.OpenSession();
		using var tx = session.BeginTransaction();

		var assert = arrangeThenAssert(session);

		session.Flush();
		session.Clear();
		assert();

		tx.Rollback();
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void SongList_AllSongs_OrderedByOrder()
	{
		var author = new User("order-" + Guid.NewGuid().ToString("N")[..8], "3939", "order@example.com", PasswordHashAlgorithms.Default);
		var list = new SongList("Order test " + Guid.NewGuid(), author);
		var songs = new[] { CreateEntry.Song(name: "A " + Guid.NewGuid()), CreateEntry.Song(name: "B " + Guid.NewGuid()), CreateEntry.Song(name: "C " + Guid.NewGuid()) };

		RunRolledBack(session =>
		{
			session.Save(author);
			foreach (var song in songs)
			{
				session.Save(song);
			}

			list.AddSong(songs[0], 3, string.Empty);
			list.AddSong(songs[1], 1, string.Empty);
			list.AddSong(songs[2], 2, string.Empty);
			session.Save(list);

			return () =>
			{
				var loaded = session.Get<SongList>(list.Id);
				loaded.AllSongs.Select(s => s.Order).Should().Equal(1, 2, 3);
				loaded.AllSongs.Select(s => s.Song.Id).Should().Equal(songs[1].Id, songs[2].Id, songs[0].Id);
			};
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void ReleaseEventSeries_AllEvents_OrderedBySeriesNumber()
	{
		var series = CreateEntry.EventSeries("Order test " + Guid.NewGuid());

		RunRolledBack(session =>
		{
			session.Save(series);
			foreach (var number in new[] { 3, 1, 2 })
			{
				session.Save(CreateEntry.SeriesEvent(series, number));
			}

			return () =>
			{
				var loaded = session.Get<VocaDb.Model.Domain.ReleaseEvents.ReleaseEventSeries>(series.Id);
				loaded.AllEvents.Select(e => e.SeriesNumber).Should().Equal(1, 2, 3);
			};
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void User_OldUsernames_NewestFirst()
	{
		var user = new User("order-" + Guid.NewGuid().ToString("N")[..8], "3939", "order@example.com", PasswordHashAlgorithms.Default);
		var now = DateTime.Now;

		RunRolledBack(session =>
		{
			session.Save(user);
			foreach (var (name, daysAgo) in new[] { ("middle", 2), ("oldest", 3), ("newest", 1) })
			{
				var old = new OldUsername(user, name) { Date = now.AddDays(-daysAgo) };
				user.OldUsernames.Add(old);
				session.Save(old);
			}

			return () =>
			{
				var loaded = session.Get<User>(user.Id);
				loaded.OldUsernames.Select(o => o.OldName).Should().Equal("newest", "middle", "oldest");
			};
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void SongHit_DateIsSetByApplication()
	{
		var song = CreateEntry.Song(name: "Hit test " + Guid.NewGuid());
		var before = DateTime.Now.AddSeconds(-1);
		var hit = new SongHit(song, 12345);

		RunRolledBack(session =>
		{
			session.Save(song);
			session.Save(hit);

			return () =>
			{
				var loaded = session.Get<SongHit>(hit.Id);
				loaded.Date.Should().BeOnOrAfter(before).And.BeOnOrBefore(DateTime.Now.AddSeconds(1));
			};
		});
	}

	private static (int Precision, int Scale) GetNumericType(ISession session, string table, string column)
	{
		var row = session.CreateSQLQuery(
				"select numeric_precision, numeric_scale from information_schema.columns " +
				"where table_schema = :schema and lower(table_name) = :table and lower(column_name) = :column")
			.SetString("schema", DatabaseConfiguration.DefaultSchema)
			.SetString("table", table)
			.SetString("column", column)
			.UniqueResult<object[]>();

		return (Convert.ToInt32(row[0]), Convert.ToInt32(row[1]));
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public void AlbumRatings_AreDecimalColumns()
	{
		var album = new Album(TranslatedString.Create("Rating test " + Guid.NewGuid()));
		var user = new User("rating-" + Guid.NewGuid().ToString("N")[..8], "3939", "rating@example.com", PasswordHashAlgorithms.Default);

		RunRolledBack(session =>
		{
			session.Save(user);
			session.Save(album);
			session.Save(user.AddAlbum(album, PurchaseStatus.Nothing, MediaType.Other, 4.5));

			return () =>
			{
				GetNumericType(session, "albums", "ratingtotal").Should().Be((9, 1));
				GetNumericType(session, "albumsforusers", "rating").Should().Be((3, 1));

				session.Get<Album>(album.Id).RatingTotal.Should().Be(4.5);
				session.Get<User>(user.Id).AllAlbums.Single().Rating.Should().Be(4.5);
			};
		});
	}
}
