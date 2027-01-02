using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using FluentMigrator;

namespace VocaDb.Migrations;

[Migration(2026_12_28_0002)]
public class MoveUniqueNameIndexesToSearchValue : Migration
{
	public override void Up()
	{
		Execute.Sql($"CREATE UNIQUE INDEX IX_TagNames_SearchValueLookup ON {TableNames.TagNames} (SearchValue) INCLUDE (Tag) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE UNIQUE INDEX IX_EventNames_SearchValueLookup ON {TableNames.EventNames} (SearchValue) INCLUDE ([Event]) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE UNIQUE INDEX IX_Tags_EnglishNameSearchValue ON {TableNames.Tags} (EnglishNameSearchValue)");

		// Still used for sorting.
		Execute.Sql($"CREATE INDEX IX_TagNames_Value ON {TableNames.TagNames} (Value) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE INDEX IX_EventNames_Value ON {TableNames.EventNames} (Value) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE INDEX IX_Tags_EnglishName ON {TableNames.Tags} (EnglishName) WITH (DROP_EXISTING = ON)");
	}

	public override void Down()
	{
		Execute.Sql($"CREATE UNIQUE INDEX IX_TagNames_Value ON {TableNames.TagNames} (Value) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE UNIQUE INDEX IX_EventNames_Value ON {TableNames.EventNames} (Value) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE UNIQUE INDEX IX_Tags_EnglishName ON {TableNames.Tags} (EnglishName) WITH (DROP_EXISTING = ON)");

		Execute.Sql($"CREATE INDEX IX_TagNames_SearchValueLookup ON {TableNames.TagNames} (SearchValue) INCLUDE (Tag) WITH (DROP_EXISTING = ON)");
		Execute.Sql($"CREATE INDEX IX_EventNames_SearchValueLookup ON {TableNames.EventNames} (SearchValue) INCLUDE ([Event]) WITH (DROP_EXISTING = ON)");
		Delete.Index("IX_Tags_EnglishNameSearchValue").OnTable(TableNames.Tags);
	}
}

[Migration(2026_12_28_0001, TransactionBehavior.None)]
public class UpdateNameSearchColumnsAfterDeploy : Migration
{
	public override void Up()
	{
		foreach (var (table, _) in AddSearchValueToNames.Tables)
			Execute.WithConnection((connection, transaction) => AddSearchValueToNames.FillSearchValues(connection, transaction, table));

		foreach (var (table, column, searchColumn) in AddNameSearchColumns.Columns)
			Execute.WithConnection((connection, transaction) => AddSearchValueToNames.FillSearchValues(connection, transaction, table, column, searchColumn));
	}

	public override void Down()
	{
	}
}

[Migration(2026_12_28_0000, TransactionBehavior.None)]
public class AddNameSearchColumns : Migration
{
	internal static readonly (string Table, string Column, string SearchColumn)[] Columns =
	[
		(TableNames.Tags, "CategoryName", "CategoryNameSearchValue"),
		(TableNames.Tags, "EnglishName", "EnglishNameSearchValue"),
		(TableNames.SongLists, "Name", "NameSearchValue"),
	];

	public override void Up()
	{
		foreach (var (table, column, searchColumn) in Columns)
		{
			if (!Schema.Table(table).Column(searchColumn).Exists())
				Create.Column(searchColumn).OnTable(table).AsCustom(AddSearchValueToNames.SearchValueType).Nullable();

			Execute.WithConnection((connection, transaction) => AddSearchValueToNames.FillSearchValues(connection, transaction, table, column, searchColumn));
		}

		foreach (var (table, _) in AddSearchValueToNames.Tables)
			Execute.WithConnection((connection, transaction) => AddSearchValueToNames.FillSearchValues(connection, transaction, table));

		// The IX_*_SearchValue indexes start with the entry id, so they cannot be used to find a name.
		foreach (var (table, entryColumn) in AddSearchValueToNames.Tables)
		{
			if (!Schema.Table(table).Index($"IX_{table}_SearchValueLookup").Exists())
				Execute.Sql($"CREATE INDEX IX_{table}_SearchValueLookup ON {table} (SearchValue) INCLUDE ({entryColumn})");
		}
	}

	public override void Down()
	{
		foreach (var (table, _) in AddSearchValueToNames.Tables)
			Delete.Index($"IX_{table}_SearchValueLookup").OnTable(table);

		foreach (var (table, _, searchColumn) in Columns)
			Delete.Column(searchColumn).FromTable(table);
	}
}

[Migration(2026_12_14_0000)]
public class AddPictureRevisionConstraints : Migration
{
	private static readonly (string Table, string MimeColumn, string RevisionColumn)[] s_columns =
	{
		(TableNames.Albums, "CoverPictureMime", "CoverPictureRevision"),
		(TableNames.Artists, "PictureMime", "PictureRevision"),
		(TableNames.Tags, "ThumbMime", "ThumbRevision"),
		(TableNames.SongLists, "ThumbMime", "ThumbRevision"),
		(TableNames.AlbumReleaseEvents, "PictureMime", "PictureRevision"),
		(TableNames.AlbumReleaseEventSeries, "PictureMime", "PictureRevision"),
		(TableNames.Users, "PictureMime", "PictureRevision"),
		(TableNames.ArchivedAlbumVersions, "CoverPictureMime", "CoverPictureRevision"),
		(TableNames.ArchivedArtistVersions, "PictureMime", "PictureRevision"),
	};

	private static string ConstraintName(string table, string revisionColumn) => $"CK_{table}_{revisionColumn}_NotNull";

	public override void Up()
	{
		foreach (var (table, mime, revision) in s_columns)
		{
			Execute.Sql($"ALTER TABLE {table} WITH CHECK ADD CONSTRAINT {ConstraintName(table, revision)} CHECK ({mime} IS NULL OR {mime} = '' OR {revision} IS NOT NULL)");
		}
	}

	public override void Down()
	{
		foreach (var (table, _, revision) in s_columns)
		{
			Execute.Sql($"ALTER TABLE {table} DROP CONSTRAINT {ConstraintName(table, revision)}");
		}
	}
}

[Migration(2026_12_10_0000)]
public class AddThumbSourceToTags : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ThumbSource").OnTable(TableNames.Tags).AsString(500).Nullable();
	}
}

[Migration(2026_12_06_0000)]
public class AddOtherPictureRevisions : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ThumbRevision").OnTable(TableNames.Tags).AsInt32().Nullable();
		Create.Column("ThumbRevision").OnTable(TableNames.SongLists).AsInt32().Nullable();
		Create.Column("PictureRevision").OnTable(TableNames.AlbumReleaseEvents).AsInt32().Nullable();
		Create.Column("PictureRevision").OnTable(TableNames.AlbumReleaseEventSeries).AsInt32().Nullable();
		Create.Column("PictureRevision").OnTable(TableNames.Users).AsInt32().Nullable();
	}
}

[Migration(2026_11_02_0000)]
public class ChangeRatingColumnsToDecimal : Migration
{
	public override void Up()
	{
		// Per-user rating: allow one decimal place (e.g. 0.5)
		Delete.DefaultConstraint().OnTable(TableNames.AlbumsForUsers).OnColumn("Rating");
		Alter.Column("Rating").OnTable(TableNames.AlbumsForUsers).AsDecimal(3, 1).NotNullable().WithDefaultValue(0.0m);

		// Album aggregate total: allow one decimal place and larger range for totals
		Delete.DefaultConstraint().OnTable(TableNames.Albums).OnColumn("RatingTotal");
		Alter.Column("RatingTotal").OnTable(TableNames.Albums).AsDecimal(9, 1).NotNullable().WithDefaultValue(0.0m);
	}

	public override void Down()
	{
		// Revert to previous integer columns. Fractional ratings (e.g. 2.5) lose their decimal part.
		Delete.DefaultConstraint().OnTable(TableNames.AlbumsForUsers).OnColumn("Rating");
		Alter.Column("Rating").OnTable(TableNames.AlbumsForUsers).AsInt32().NotNullable().WithDefaultValue(0);
		Delete.DefaultConstraint().OnTable(TableNames.Albums).OnColumn("RatingTotal");
		Alter.Column("RatingTotal").OnTable(TableNames.Albums).AsInt32().NotNullable().WithDefaultValue(0);
	}
}

/// <summary>
/// Revision of artist and album main pictures, part of the image key ({id}-{revision}).
/// </summary>
[Migration(2026_10_24_0000)]
public class AddPictureRevisions : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PictureRevision").OnTable(TableNames.Artists).AsInt32().Nullable();
		Create.Column("CoverPictureRevision").OnTable(TableNames.Albums).AsInt32().Nullable();
		Create.Column("PictureRevision").OnTable(TableNames.ArchivedArtistVersions).AsInt32().Nullable();
		Create.Column("CoverPictureRevision").OnTable(TableNames.ArchivedAlbumVersions).AsInt32().Nullable();
	}
}

/// <summary>
/// Second step of <see cref="AddSearchValueToNames"/>: run it after the version that sets SearchValue is deployed.
/// Fills SearchValue for the names that the previous version added or renamed in between.
/// </summary>
[Migration(2026_10_18_0001, TransactionBehavior.None)]
public class UpdateSearchValuesAfterDeploy : Migration
{
	public override void Up()
	{
		foreach (var (table, _) in AddSearchValueToNames.Tables)
			Execute.WithConnection((connection, transaction) => AddSearchValueToNames.FillSearchValues(connection, transaction, table));
	}

	public override void Down()
	{
	}
}

/// Runs without a transaction, so that it can run while the previous version of the site is up
[Migration(2026_10_18_0000, TransactionBehavior.None)]
public class AddSearchValueToNames : Migration
{
	internal const string SearchValueType = "nvarchar(255) collate Latin1_General_100_BIN2";
	private const int BatchSize = 1000;

	internal static readonly (string Table, string EntryColumn)[] Tables =
	[
		(TableNames.SongNames, "Song"),
		(TableNames.ArtistNames, "Artist"),
		(TableNames.AlbumNames, "Album"),
		(TableNames.TagNames, "Tag"),
		(TableNames.EventNames, "Event"),
		(TableNames.EventSeriesNames, "Series"),
		("VenueNames", "Venue"),
	];

	/// <summary>
	/// Same as NameSearchHelper.Normalize in VocaDbModel
	/// </summary>
	private static string Normalize(string value)
	{
		string normalized;
		try
		{
			normalized = value.Normalize(NormalizationForm.FormKC);
		}
		catch (ArgumentException)
		{
			normalized = value;
		}

		var chars = normalized.ToUpperInvariant().ToCharArray();

		for (var i = 0; i < chars.Length; i++)
		{
			var c = chars[i];
			if ((c >= '\u3041' && c <= '\u3096') || c == '\u309D' || c == '\u309E')
				chars[i] = (char)(c + 0x60);
		}

		return new string(chars, 0, Math.Min(chars.Length, 255)).TrimEnd(' ');
	}

	private static void AddParameter(IDbCommand command, string name, DbType type, object value, int size = 0)
	{
		var parameter = command.CreateParameter();
		parameter.ParameterName = name;
		parameter.DbType = type;
		parameter.Size = size;
		parameter.Value = value;
		command.Parameters.Add(parameter);
	}

	internal static void FillSearchValues(IDbConnection connection, IDbTransaction? transaction, string table,
		string column = "Value", string searchColumn = "SearchValue")
	{
		var names = new List<(int Id, string SearchValue)>();

		using (var command = connection.CreateCommand())
		{
			command.Transaction = transaction;
			command.CommandText = $"SELECT Id, {column}, {searchColumn} FROM {table} ORDER BY Id";

			using var reader = command.ExecuteReader();
			while (reader.Read())
			{
				var searchValue = Normalize(reader.GetString(1));
				if (reader.IsDBNull(2) || reader.GetString(2) != searchValue)
					names.Add((reader.GetInt32(0), searchValue));
			}
		}

		for (var start = 0; start < names.Count; start += BatchSize)
		{
			using var command = connection.CreateCommand();
			command.Transaction = transaction;
			command.CommandTimeout = 0;

			var batch = names.GetRange(start, Math.Min(BatchSize, names.Count - start));
			for (var i = 0; i < batch.Count; i++)
			{
				AddParameter(command, $"@i{i}", DbType.Int32, batch[i].Id);
				AddParameter(command, $"@v{i}", DbType.String, batch[i].SearchValue, 255);
			}

			var values = string.Join(", ", batch.Select((_, i) => $"(@i{i}, @v{i})"));
			command.CommandText = $"UPDATE n SET {searchColumn} = v.SearchValue FROM {table} n JOIN (VALUES {values}) v(Id, SearchValue) ON n.Id = v.Id";
			command.ExecuteNonQuery();
		}
	}

	public override void Up()
	{
		foreach (var (table, entryColumn) in Tables)
		{
			if (!Schema.Table(table).Column("SearchValue").Exists())
				Create.Column("SearchValue").OnTable(table).AsCustom(SearchValueType).Nullable();

			Execute.WithConnection((connection, transaction) => FillSearchValues(connection, transaction, table));

			if (!Schema.Table(table).Index($"IX_{table}_SearchValue").Exists())
				Execute.Sql($"CREATE INDEX IX_{table}_SearchValue ON {table} ({entryColumn}) INCLUDE (SearchValue)");
		}

		Execute.Sql($"CREATE INDEX IX_SongNames_Value ON {TableNames.SongNames} (Value) INCLUDE (Song, SearchValue) WITH (DROP_EXISTING = ON)");
	}

	public override void Down()
	{
		Execute.Sql($"CREATE INDEX IX_SongNames_Value ON {TableNames.SongNames} (Value) INCLUDE (Song) WITH (DROP_EXISTING = ON)");

		foreach (var (table, _) in Tables)
		{
			Delete.Index($"IX_{table}_SearchValue").OnTable(table);
			Delete.Column("SearchValue").FromTable(table);
		}
	}
}

[Migration(2026_02_23_0000)]
public class ExpandAdditionalNamesString : Migration
{
	private static readonly string[] _tables =
	[
		TableNames.Artists,
		TableNames.Albums,
		TableNames.Songs,
		TableNames.Tags,
		TableNames.AlbumReleaseEvents,
		TableNames.AlbumReleaseEventSeries,
		TableNames.Venues,
	];

	public override void Up()
	{
		// SQL Server won't ALTER COLUMN when a DEFAULT constraint references it,
		// so we drop the constraint first, alter, then re-add it.
		foreach (var table in _tables)
		{
			Execute.Sql($"ALTER TABLE [dbo].[{table}] DROP CONSTRAINT [DF_{table}_AdditionalNamesString]");
			Execute.Sql($"ALTER TABLE [dbo].[{table}] ALTER COLUMN [AdditionalNamesString] NVARCHAR(MAX) NOT NULL");
			Execute.Sql($"ALTER TABLE [dbo].[{table}] ADD CONSTRAINT [DF_{table}_AdditionalNamesString] DEFAULT (N'') FOR [AdditionalNamesString]");
		}
	}

	public override void Down()
	{
		foreach (var table in _tables)
		{
			Execute.Sql($"ALTER TABLE [dbo].[{table}] DROP CONSTRAINT [DF_{table}_AdditionalNamesString]");
			Execute.Sql($"ALTER TABLE [dbo].[{table}] ALTER COLUMN [AdditionalNamesString] NVARCHAR(1024) NOT NULL");
			Execute.Sql($"ALTER TABLE [dbo].[{table}] ADD CONSTRAINT [DF_{table}_AdditionalNamesString] DEFAULT (N'') FOR [AdditionalNamesString]");
		}
	}
}

[Migration(2026_02_11_0000)]
public class AddCommentsLocked : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CommentsLocked").OnTable(TableNames.Songs).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.Albums).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.Artists).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.AlbumReleaseEvents).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.Tags).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.SongLists).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.Users).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("CommentsLocked").OnTable(TableNames.DiscussionTopics).InSchema(SchemaNames.Discussions).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2026_02_06_0000)]
public class AddStatusToArchivedEventVersions : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Status]").OnTable(TableNames.ArchivedEventVersions).AsString(10).NotNullable().WithDefaultValue("Finished");
		Create.Column("[Status]").OnTable(TableNames.ArchivedEventSeriesVersions).AsString(10).NotNullable().WithDefaultValue("Finished");
	}
}

[Migration(2026_01_29_0000)]
public class AddDescriptionToPVs : Migration
{
	public override void Up()
	{
		Create.Column("Description")
			.OnTable(TableNames.PVsForSongs)
			.AsString(int.MaxValue)
			.Nullable();

		Create.Column("Description")
			.OnTable(TableNames.PVsForAlbums)
			.AsString(int.MaxValue)
			.Nullable();

		Create.Column("Description")
			.OnTable(TableNames.PVsForEvents)
			.AsString(int.MaxValue)
			.Nullable();
	}

	public override void Down()
	{
		Delete.Column("Description")
			.FromTable(TableNames.PVsForSongs);

		Delete.Column("Description")
			.FromTable(TableNames.PVsForAlbums);

		Delete.Column("Description")
			.FromTable(TableNames.PVsForEvents);
	}
}

[Migration(2026_01_21_0000)]
public class MigrateEmptyCultureCodesToUnknown : Migration
{
	public override void Up()
	{
		Execute.Sql($"UPDATE {TableNames.CultureCodesForLyrics} SET CultureCode = 'und' WHERE CultureCode = ''");
		Execute.Sql($"UPDATE {TableNames.CultureCodesForSongs} SET CultureCode = 'und' WHERE CultureCode = ''");
		Execute.Sql($"UPDATE {TableNames.CultureCodesForArtists} SET CultureCode = 'und' WHERE CultureCode = ''");
		Execute.Sql($"UPDATE UserKnownLanguages SET CultureCode = 'und' WHERE CultureCode = ''");
	}

	public override void Down()
	{
	}
}

[Migration(2026_01_08_0000)]
public class AddConfigTable : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.Configs)
			.WithColumn("Id").AsInt32().PrimaryKey($"PK_{TableNames.Configs}").Identity().NotNullable()
			.WithColumn("Type").AsString(50).NotNullable().Unique()
			.WithColumn("Value").AsString(int.MaxValue).Nullable()
			.WithColumn("Updated").AsDateTime().NotNullable();
	}

	public override void Down()
	{
		Delete.Table(TableNames.Configs);
	}
}

[Migration(2026_01_04_0000)]
public class AddLengthToPVsForAlbumsAndEvents : Migration
{
	public override void Up()
	{
		Create.Column("Length")
			.OnTable(TableNames.PVsForAlbums)
			.AsInt32()
			.NotNullable()
			.WithDefaultValue(0);

		Create.Column("Length")
			.OnTable(TableNames.PVsForEvents)
			.AsInt32()
			.NotNullable()
			.WithDefaultValue(0);
	}

	public override void Down()
	{
		Delete.Column("Length")
			.FromTable(TableNames.PVsForAlbums);

		Delete.Column("Length")
			.FromTable(TableNames.PVsForEvents);
	}
}

[Migration(2025_03_24_0000)]
public class IncreaseEntryReportLength : Migration
{
	public override void Up()
	{
		Alter.Column("Notes")
			.OnTable(TableNames.EntryReports)
			.AsString(4000)
			.NotNullable();
	}

	public override void Down()
	{
	}
}

[Migration(2025_02_03_0000)]
public class IncreaseIpLengthTo45 : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.UserOptions).OnColumn("LastLoginAddress");
		Alter.Column("LastLoginAddress")
			.OnTable(TableNames.UserOptions)
			.AsString(45)
			.NotNullable()
			.WithDefaultValue(String.Empty);
	}

	public override void Down()
	{
	}
}

[Migration(2025_02_02_0000)]
public class IncreaseIpLength : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.UserOptions).OnColumn("LastLoginAddress");
		Alter.Column("LastLoginAddress")
			.OnTable(TableNames.UserOptions)
			.AsString(38)
			.NotNullable()
			.WithDefaultValue(String.Empty);
	}

	public override void Down()
	{
	}
}

[Migration(2024_07_18_0000)]
public class MigrateTagTargetsVoiceSynthesizer : Migration
{
	public override void Up()
	{
		Execute.Sql($@"
			insert into {TableNames.TagTargets} (TagId, TargetType)
			select id, 'voicesynthesizer'
			from tags
			where (Targets & 2) = 2 and Targets != 1073741823;
		");
		
		Execute.Sql($@"
			insert into {TableNames.TagTargets} (TagId, TargetType)
			select id, 'all'
			from tags
			where Targets = 1073741823;
		");
	}

	public override void Down()
	{
	}
}

[Migration((2024_07_01_0000))]
public class MigrateTagTargets : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.TagTargets)
			.WithColumn("Id").AsInt32().PrimaryKey().Identity()
			.WithColumn("TagId").AsInt32().ForeignKey(TableNames.Tags, "Id").Indexed()
			.WithColumn("TargetType").AsString(50).NotNullable();
		Execute.Sql($@"
			insert into {TableNames.TagTargets} (TagId, TargetType)
			select id, 'song'
			from tags
			where (Targets & 64) = 64 and Targets != 1073741823;
		");
		
		Execute.Sql($@"
			insert into {TableNames.TagTargets} (TagId, TargetType)
			select id, 'album'
			from tags
			where (Targets & 1) = 1 and Targets != 1073741823;
		");
		
		Execute.Sql($@"
			insert into {TableNames.TagTargets} (TagId, TargetType)
			select id, 'artist'
			from tags
			where (Targets & 2) = 2 and Targets != 1073741823;
		");
		
		Execute.Sql($@"
			insert into {TableNames.TagTargets} (TagId, TargetType)
			select id, 'releaseevent'
			from tags
			where (Targets & 16) = 16 and Targets != 1073741823;
		");
	}

	public override void Down()
	{
	}
}

[Migration(2024_04_09_2224)]
public class UpdateNicoThumbnails : Migration
{
	public override void Up()
	{
		Execute.Sql($@"
			UPDATE PVsForSongs
				SET ThumbUrl = REPLACE(ThumbUrl, 'http://', 'https://')
				WHERE ThumbUrl LIKE '%smilevideo.jp%'
        ");
		
		Execute.Sql($@"
			UPDATE PVsForSongs
				SET ThumbUrl = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ThumbUrl, 'https://tn-skr4.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn-skr3.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn-skr2.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn-skr1.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/')
		");
		
		Execute.Sql($@"
			UPDATE PVsForSongs
				SET ThumbUrl = CONCAT(ThumbUrl, '/', SUBSTRING(ThumbUrl, CHARINDEX('/thumbnails/', ThumbUrl) + LEN('/thumbnails/'), LEN(ThumbUrl) - CHARINDEX('/thumbnails/', ThumbUrl) - LEN('/thumbnails/') + 1))
				WHERE ThumbUrl LIKE '%new:https://nicovideo.cdn.nimg.jp%'
		");
		
		Execute.Sql($@"
			UPDATE PVsForSongs
				SET ThumbUrl = REPLACE(ThumbUrl, 'new:https://nicovideo.cdn', 'https://nicovideo.cdn')
		");
		
		Execute.Sql($@"
			UPDATE Songs
				SET ThumbUrl = REPLACE(ThumbUrl, 'http://', 'https://')
				WHERE ThumbUrl LIKE '%smilevideo.jp%'
        ");
		
		Execute.Sql($@"
			UPDATE Songs
				SET ThumbUrl = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ThumbUrl, 'https://tn-skr4.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn-skr3.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn-skr2.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn-skr1.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/'), 'https://tn.smilevideo.jp/smile?i=', 'new:https://nicovideo.cdn.nimg.jp/thumbnails/')
		");
		
		Execute.Sql($@"
			UPDATE Songs
				SET ThumbUrl = CONCAT(ThumbUrl, '/', SUBSTRING(ThumbUrl, CHARINDEX('/thumbnails/', ThumbUrl) + LEN('/thumbnails/'), LEN(ThumbUrl) - CHARINDEX('/thumbnails/', ThumbUrl) - LEN('/thumbnails/') + 1))
				WHERE ThumbUrl LIKE '%new:https://nicovideo.cdn.nimg.jp%'
		");
		
		Execute.Sql($@"
			UPDATE Songs
				SET ThumbUrl = REPLACE(ThumbUrl, 'new:https://nicovideo.cdn', 'https://nicovideo.cdn')
		");
	}

	public override void Down()
	{
	}
}

[Migration(2023_07_14_2127)]
public class CrossfadesUnavailable : Migration
{

	public override void Up()
	{
		Create.Column("Disabled")
			.OnTable(TableNames.PVsForAlbums)
			.AsBoolean()
			.NotNullable()
			.WithDefaultValue(false);
	}

	public override void Down()
	{
	}
}

// Migration version format: YYYY_MM_DD_HHmm
[Migration(2023_07_04_1239)]
public class MultipleReleaseEvents : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.ReleaseEventsForEntries)
			.WithColumn("ReleaseEvent").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("Album").AsInt32().Nullable().ForeignKey(TableNames.Albums, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("Song").AsInt32().Nullable().ForeignKey(TableNames.Songs, "Id").OnDelete(Rule.Cascade).Indexed();

		Execute.Sql($@"insert into {TableNames.ReleaseEventsForEntries} (ReleaseEvent, Album, Song)
			select ReleaseEvent, Id, null from Albums
			where ReleaseEvent is not null
			union
			select ReleaseEvent, null, Id from Songs
			where ReleaseEvent is not null
		");
	}

	public override void Down()
	{
	}

}

[Migration(2023_06_07_1254)]
public class IncreaseChangedFieldsLength : Migration
{
	public override void Up()
	{

		Alter.Column("ChangedFields")
			.OnTable(TableNames.ArchivedTagVersions)
			.AsAnsiString(1000)
			.NotNullable()
			.WithDefaultValue(string.Empty);
	}

	public override void Down()
	{
	}

}

[Migration(2023_06_01_1258)]
public class AddArtistCultureCodes : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.CultureCodesForArtists)
			.WithColumn("Id").AsInt32().Identity().PrimaryKey()
			.WithColumn("ArtistId").AsInt32().NotNullable().ForeignKey(TableNames.Artists, "Id")
			.WithColumn("CultureCode").AsString(3).NotNullable().WithDefaultValue(string.Empty);
	}

	public override void Down()
	{
	}

}

[Migration(2023_05_28_1150)]
public class MigrateCultureCodes : Migration
{
	public override void Up()
	{
		Execute.Sql($@"insert into {TableNames.CultureCodesForLyrics} (LyricId, CultureCode)
			select {TableNames.LyricsForSongs}.Id, rtrim(ltrim(value)) as CultureCode
			from {TableNames.LyricsForSongs}
			cross apply string_split({TableNames.LyricsForSongs}.CultureCode, ',')
		");
		Delete.Column("CultureCode").FromTable(TableNames.LyricsForSongs);
	}

	public override void Down()
	{
	}

}

[Migration(2023_05_27_0550)]
public class SongCultureCode : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.CultureCodesForLyrics)
			.WithColumn("Id").AsInt32().Identity().PrimaryKey()
			.WithColumn("LyricId").AsInt32().NotNullable().ForeignKey(TableNames.LyricsForSongs, "Id")
			.WithColumn("CultureCode").AsString(3).NotNullable().WithDefaultValue(string.Empty);
		Create.Table(TableNames.CultureCodesForSongs)
			.WithColumn("Id").AsInt32().Identity().PrimaryKey()
			.WithColumn("SongId").AsInt32().NotNullable().ForeignKey(TableNames.Songs, "Id")
			.WithColumn("CultureCode").AsString(3).NotNullable().WithDefaultValue(string.Empty);
	}

	public override void Down()
	{
	}

}

[Migration(2023_05_21_0245)]
public class IncreaseCultureCodeLength : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.LyricsForSongs).OnColumn("CultureCode");
		Alter.Column("CultureCode").OnTable(TableNames.LyricsForSongs).AsString(100).NotNullable().WithDefaultValue(string.Empty);
	}

	public override void Down()
	{
	}
}

[Migration(2022_03_19_0300)]
public class UserPicture : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PictureMime").OnTable(TableNames.Users).AsString(32).Nullable();
	}
}

[Migration(2021_12_16_2300)]
public class RemoveFK_TagComments_TagsFromTagComments : Migration
{
	public override void Up()
	{
		Delete.ForeignKey("FK_TagComments_Tags").OnTable(TableNames.TagComments);
	}

	public override void Down()
	{
		throw new NotImplementedException();
	}
}

[Migration(2021_05_26_0026)]
public class Webhook : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.Webhooks)
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Url").AsString().NotNullable().Unique()
			.WithColumn("WebhookEvents").AsInt32().NotNullable();
	}
}

[Migration(2021_02_19_0000)]
public class SongMilliBpm : Migration
{
	public override void Up()
	{
		Create.Column("MinMilliBpm").OnTable(TableNames.Songs).AsInt32().Nullable();
		Create.Column("MaxMilliBpm").OnTable(TableNames.Songs).AsInt32().Nullable();

		// TODO: remove this column
		Create.Column("OldData").OnTable(TableNames.ArchivedSongVersions).AsXml().Nullable();

		Execute.Sql($"update {TableNames.Songs} set MinMilliBpm = MinBpm * 1000, MaxMilliBpm = MaxBpm * 1000");
		Execute.Sql($"update {TableNames.ArchivedSongVersions} set OldData = [Data]");
		Execute.Sql($"update {TableNames.ArchivedSongVersions} set [Data] = replace(replace(replace(replace(cast([Data] as nvarchar(max)), '<MinBpm', '<MinMilliBpm'), '<MaxBpm', '<MaxMilliBpm'), '</MinBpm>', '</MinMilliBpm>'), '</MaxBpm>', '</MaxMilliBpm>') where ChangedFields like '%Bpm%'");
	}

	public override void Down()
	{
		throw new NotImplementedException();
	}
}

[Migration(2021_01_21_2200)]
public class SongBpm : AutoReversingMigration
{
	public override void Up()
	{
		// TODO: remove these columns
		Create.Column("MinBpm").OnTable(TableNames.Songs).AsInt32().Nullable();
		Create.Column("MaxBpm").OnTable(TableNames.Songs).AsInt32().Nullable();
	}
}

[Migration(2020_12_03_2000)]
public class WebLinkDisabled : AutoReversingMigration
{
	public override void Up()
	{
		var webLinkTables = new[]
		{
			TableNames.AlbumWebLinks,
			TableNames.ArtistWebLinks,
			TableNames.ReleaseEventWebLinks,
			TableNames.ReleaseEventSeriesWebLinks,
			TableNames.SongWebLinks,
			TableNames.TagWebLinks,
			TableNames.UserWebLinks,
			TableNames.VenueWebLinks,
		};

		foreach (var table in webLinkTables)
			Create.Column("Disabled").OnTable(table).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2020_11_20_2000)]
public class Comments : Migration
{
	public override void Up()
	{
		// TODO: remove these columns
		Alter.Column("AuthorName").OnTable(TableNames.AlbumComments).AsString(100).Nullable();
		Alter.Column("AuthorName").OnTable(TableNames.DiscussionComments).InSchema(SchemaNames.Discussions).AsString(100).Nullable();
		Alter.Column("Author").OnTable(TableNames.DiscussionTopics).InSchema(SchemaNames.Discussions).AsInt32().Nullable();
		Alter.Column("Content").OnTable(TableNames.DiscussionTopics).InSchema(SchemaNames.Discussions).AsString(int.MaxValue).Nullable();

		// Rename columns on `DiscussionTopics` table.
		Rename.Column("Content").OnTable(TableNames.DiscussionTopics).InSchema(SchemaNames.Discussions).To("Message");

		// Rename columns on `AlbumReviews` table.
		Rename.Column("Date").OnTable(TableNames.AlbumReviews).To("Created");
		Rename.Column("Text").OnTable(TableNames.AlbumReviews).To("Message");
		Rename.Column("User").OnTable(TableNames.AlbumReviews).To("Author");

		// Create `Comments` table.
		Create.Table(TableNames.Comments)
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Author").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Created").AsDateTime().NotNullable()
			.WithColumn("Deleted").AsBoolean().NotNullable().WithDefaultValue(false)
			.WithColumn("Message").AsString(int.MaxValue).NotNullable()
			.WithColumn("LanguageCode").AsString(8).Nullable()
			.WithColumn("Title").AsString(200).Nullable()
			.WithColumn("EntryType").AsString(20).NotNullable()
			.WithColumn("Album").AsInt32().Nullable().ForeignKey(TableNames.Albums, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("Artist").AsInt32().Nullable().ForeignKey(TableNames.Artists, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("Topic").AsInt32().Nullable().ForeignKey(foreignKeyName: null, "discussions", TableNames.DiscussionTopics, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("ReleaseEvent").AsInt32().Nullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("Song").AsInt32().Nullable().ForeignKey(TableNames.Songs, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("SongList").AsInt32().Nullable().ForeignKey(TableNames.SongLists, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("Tag").AsInt32().Nullable().ForeignKey(TableNames.Tags, "Id").OnDelete(Rule.Cascade).Indexed()
			.WithColumn("User").AsInt32().Nullable().ForeignKey(TableNames.Users, "Id").Indexed()
			// TODO: remove these columns
			.WithColumn("OldTable").AsString().Nullable()
			.WithColumn("OldId").AsInt32().Nullable();

		Execute.Sql(@"insert into Comments(OldTable, OldId, EntryType, Album, Artist, Topic, ReleaseEvent, Song, SongList, Tag, [User], Author, Created, Message, Deleted, LanguageCode, Title)
select 'AlbumComments', Id, 'AlbumComment', Album, null, null, null, null, null, null, null, Author, Created, Message, 0, null, null from AlbumComments
union
select 'ArtistComments', Id, 'ArtistComment', null, Artist, null, null, null, null, null, null, Author, Created, Message, 0, null, null from ArtistComments
union
select 'discussions.DiscussionComments', Id, 'DiscussionComment', null, null, Topic, null, null, null, null, null, Author, Created, Message, 0, null, null from discussions.DiscussionComments
union
select 'ReleaseEventComments', Id, 'ReleaseEventComment', null, null, null, ReleaseEvent, null, null, null, null, Author, Created, Message, 0, null, null from ReleaseEventComments
union
select 'SongComments', Id, 'SongComment', null, null, null, null, Song, null, null, null, Author, Created, Message, 0, null, null from SongComments
union
select 'SongListComments', Id, 'SongListComment', null, null, null, null, null, SongList, null, null, Author, Created, Message, 0, null, null from SongListComments
union
select 'TagComments', Id, 'TagComment', null, null, null, null, null, null, Tag, null, Author, Created, Message, 0, null, null from TagComments
union
select 'UserComments', Id, 'UserComment', null, null, null, null, null, null, null, [User], Author, Created, Message, 0, null, null from UserComments
union
select 'discussions.DiscussionTopics', Id, 'DiscussionComment', null, null, Id, null, null, null, null, null, Author, Created, Message, Deleted, null, null from discussions.DiscussionTopics
union
select 'AlbumReviews', Id, 'AlbumReview', Album, null, null, null, null, null, null, null, Author, Created, Message, 0, LanguageCode, Title from AlbumReviews
order by Created");
	}

	public override void Down()
	{
		throw new NotImplementedException();
	}
}

[Migration(2020_07_19_2000)]
public class ArchivedEntryVersionHidden : AutoReversingMigration
{
	public override void Up()
	{
		var archivedVersionTables = new[]
		{
			TableNames.ArchivedAlbumVersions,
			TableNames.ArchivedArtistVersions,
			TableNames.ArchivedEventSeriesVersions,
			TableNames.ArchivedEventVersions,
			TableNames.ArchivedSongListVersions,
			TableNames.ArchivedSongVersions,
			TableNames.ArchivedTagVersions,
			TableNames.ArchivedVenueVersions,
		};

		foreach (var table in archivedVersionTables)
			Create.Column("Hidden").OnTable(table).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2020_05_28_2100)]
public class SongNotesLength : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.Songs).OnColumn("Notes");
		Alter.Table(TableNames.Songs).AlterColumn("Notes").AsString(int.MaxValue).NotNullable().WithDefaultValue("");
	}

	public override void Down()
	{
		Delete.DefaultConstraint().OnTable(TableNames.Songs).OnColumn("Notes");
		Alter.Table(TableNames.Songs).AlterColumn("Notes").AsString(2000).NotNullable().WithDefaultValue("");
	}
}

[Migration(2020_03_30_2300)]
public class UserNormalizedEmail : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("NormalizedEmail").OnTable(TableNames.Users).AsString(50).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(2020_03_22_0000)]
public class VenueAddressCountryCode : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("AddressCountryCode").OnTable(TableNames.Venues).AsString(10).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(2020_03_01_1300)]
public class ArchivedReleaseEventRenameVenue : Migration
{
	public override void Up()
	{
		Execute.Sql("UPDATE [ArchivedEventVersions] SET ChangedFields = REPLACE(ChangedFields, 'Venue', 'VenueName') WHERE ChangedFields LIKE '%Venue%' AND NOT ChangedFields LIKE '%VenueName%'");
	}

	public override void Down()
	{
		Execute.Sql("UPDATE [ArchivedEventVersions] SET ChangedFields = REPLACE(ChangedFields, 'VenueName', 'Venue') WHERE ChangedFields LIKE '%VenueName%'");
	}
}

[Migration(2020_03_01_1000)]
public class VenueCreateDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CreateDate").OnTable(TableNames.Venues).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

[Migration(2020_02_28_1700)]
public class ReleaseEventRenameVenue : AutoReversingMigration
{
	public override void Up()
	{
		Rename.Column("[Venue]").OnTable(TableNames.AlbumReleaseEvents).To("VenueName");
		Rename.Column("[VenueEntry]").OnTable(TableNames.AlbumReleaseEvents).To("Venue");
	}
}

[Migration(2020_02_27_2100)]
public class EventVenues : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("Venues")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Description").AsString(int.MaxValue).NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("Version").AsInt32().NotNullable().WithDefaultValue(0)
			.WithColumn("Deleted").AsBoolean().NotNullable().WithDefaultValue(false)
			.WithColumn("Status").AsString(10).NotNullable().WithDefaultValue("Draft")
			.WithColumn("Address").AsString().NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("DefaultNameLanguage").AsString(20).NotNullable().WithDefaultValue("English")
			.WithColumn("JapaneseName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("RomajiName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("EnglishName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("AdditionalNamesString").AsString(1024).NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("Latitude").AsDouble().Nullable()
			.WithColumn("Longitude").AsDouble().Nullable();

		Create.Table("ArchivedVenueVersions")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Author").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id")
			.WithColumn("ChangedFields").AsAnsiString(100).NotNullable()
			.WithColumn("CommonEditEvent").AsAnsiString(30).NotNullable()
			.WithColumn("Created").AsDateTime().NotNullable()
			.WithColumn("Data").AsXml().NotNullable()
			.WithColumn("Venue").AsInt32().NotNullable().ForeignKey(TableNames.Venues, "Id").OnDelete(Rule.Cascade)
			.WithColumn("IsSnapshot").AsBoolean().NotNullable().WithDefaultValue(true)
			.WithColumn("Notes").AsString(200).NotNullable()
			.WithColumn("Status").AsString(10).NotNullable().WithDefaultValue("Draft")
			.WithColumn("Version").AsInt32().NotNullable();

		Create.Table("VenueNames")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Venue").AsInt32().NotNullable().ForeignKey(TableNames.Venues, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Language").AsString(16).NotNullable()
			.WithColumn("Value").AsString().NotNullable();

		Create.Table("VenueWebLinks")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Category").AsAnsiString(20).NotNullable()
			.WithColumn("Description").AsString(512).NotNullable()
			.WithColumn("Venue").AsInt32().NotNullable().ForeignKey(TableNames.Venues, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Url").AsString(512).NotNullable();

		Alter.Table(TableNames.EntryReports).AddColumn("Venue").AsInt32().Nullable().ForeignKey(TableNames.Venues, "Id").OnDelete(Rule.Cascade);

		Create.Column("Venue").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey(TableNames.Venues, "Id").OnDelete(Rule.Cascade);

		Create.Column("ArchivedVenueVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey(TableNames.ArchivedVenueVersions, "Id").OnDelete(Rule.None);

		Create.Column("VenueEntry").OnTable(TableNames.AlbumReleaseEvents).AsInt32().Nullable().ForeignKey(TableNames.Venues, "Id").OnDelete(Rule.SetNull);
	}
}

[Migration(2020_02_08_1800)]
public class IPRuleAddressUniqueIndex : AutoReversingMigration
{
	public override void Up()
	{
		Create.Index("UX_IPRules_Address").OnTable(TableNames.IPRules).OnColumn("Address").Ascending().WithOptions().Unique();
	}
}

[Migration(2020_02_07_2000)]
public class UserCustomTitle : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CustomTitle").OnTable(TableNames.UserOptions).AsString(200).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(2020_02_05_1900)]
public class EventDescriptionLength : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.AlbumReleaseEvents).OnColumn("Description");
		Alter.Column("Description").OnTable(TableNames.AlbumReleaseEvents).AsString(int.MaxValue).NotNullable().WithDefaultValue(string.Empty);
		Delete.DefaultConstraint().OnTable(TableNames.AlbumReleaseEventSeries).OnColumn("Description");
		Alter.Column("Description").OnTable(TableNames.AlbumReleaseEventSeries).AsString(int.MaxValue).NotNullable().WithDefaultValue(string.Empty);
	}

	public override void Down() { }
}

[Migration(2020_01_05_1600)]
public class TagRelatedEntries : AutoReversingMigration
{
	public override void Up()
	{
		var tableName = "EntryTypeToTagMappings";
		Create.Table(tableName)
			.WithColumn(ColumnNames.Id).AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("EntryType").AsString(20).NotNullable()
			.WithColumn("SubType").AsString(30).NotNullable()
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, ColumnNames.Id).OnDelete(Rule.Cascade);

		Create.Index("UX_EntryTypeToTagMappings_EntryType").OnTable(tableName)
			.OnColumn("EntryType").Ascending()
			.OnColumn("SubType").Ascending()
			.WithOptions().Unique();

		Create.Index("UX_EntryTypeToTagMappings_Tag").OnTable(tableName)
			.OnColumn("Tag").Ascending()
			.WithOptions().Unique();
	}
}

[Migration(2019_11_17_0100)]
public class SongListTags : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("SongListTagUsages")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Count").AsInt32().NotNullable()
			.WithColumn("SongList").AsInt32().NotNullable().ForeignKey(TableNames.SongLists, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id")
			.WithColumn("Date").AsDateTime().NotNullable();
		Create.Table("SongListTagVotes")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Usage").AsInt64().NotNullable().ForeignKey("SongListTagUsages", "Id").OnDelete(Rule.Cascade)
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id");
		Create.Index("UX_SongListTagUsages").OnTable("SongListTagUsages").OnColumn("SongList").Ascending()
			.OnColumn("Tag").Ascending().WithOptions().Unique();
		Create.Index("IX_SongListTagUsages_Tag").OnTable("SongListTagUsages").OnColumn("Tag").Ascending();
	}
}

[Migration(2019_04_14_1300)]
public class ArchivedEntryVersionChangedFieldsLength : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Column("ChangedFields").OnTable(TableNames.ArchivedAlbumVersions).AsAnsiString(1000).NotNullable().WithDefaultValue(string.Empty);
		Alter.Column("ChangedFields").OnTable(TableNames.ArchivedArtistVersions).AsAnsiString(1000).NotNullable().WithDefaultValue(string.Empty);
		Alter.Column("ChangedFields").OnTable(TableNames.ArchivedSongVersions).AsAnsiString(1000).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(2019_03_12_2100)]
public class SongNameIndex : AutoReversingMigration
{
	public override void Up()
	{
		if (!Schema.Table(TableNames.SongNames).Index("IX_SongNames").Exists())
		{
			Create.Index("IX_SongNames").OnTable(TableNames.SongNames).OnColumn("Song").Ascending();
		}
	}
}

[Migration(2019_01_27_1700)]
public class AlbumReviews : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.AlbumReviews)
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Album").AsInt32().NotNullable().ForeignKey(TableNames.Albums, "Id").OnDelete(Rule.Cascade)
			.WithColumn("[Date]").AsDateTime().NotNullable()
			.WithColumn("LanguageCode").AsString(8).NotNullable()
			.WithColumn("Text").AsString(4000).NotNullable()
			.WithColumn("Title").AsString(200).NotNullable()
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id").OnDelete(Rule.Cascade);
		Create.Index("UX_AlbumReviews").OnTable(TableNames.AlbumReviews)
			.OnColumn("Album").Ascending()
			.OnColumn("[User]").Ascending()
			.OnColumn("LanguageCode").Ascending()
			.WithOptions().Unique();
	}
}

[Migration(2019_01_17_2200)]
public class AuditLogEntryEntryLink : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("EntryId").OnTable(TableNames.AuditLogEntries).AsInt32().NotNullable().WithDefaultValue(0);
		Create.Column("EntryType").OnTable(TableNames.AuditLogEntries).AsString(20).Nullable();
	}
}

[Migration(2018_11_03_2000)]
public class EventNameExtend : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Column("EnglishName").OnTable(TableNames.AlbumReleaseEvents).AsString(255).NotNullable();
		Alter.Column("EnglishName").OnTable(TableNames.AlbumReleaseEventSeries).AsString(255).NotNullable();
	}
}

[Migration(2018_07_19_1900)]
public class LyricsUrlExtend : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Column("URL").OnTable(TableNames.LyricsForSongs).AsString(500).NotNullable();
	}
}

[Migration(2018_07_18_1900)]
public class EntryReportCloseDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ClosedAt").OnTable(TableNames.EntryReports).AsDateTime().Nullable();
	}
}

[Migration(2017_12_10_1900)]
public class PublishDateForAllPVs : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PublishDate").OnTable(TableNames.PVsForAlbums).AsDateTime().Nullable();
		Create.Column("PublishDate").OnTable(TableNames.PVsForEvents).AsDateTime().Nullable();
	}
}

[Migration(2017_11_12_2100)]
public class TagMappingCreateDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CreateDate").OnTable(TableNames.TagMappings).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

[Migration(2017_10_01_1400)]
public class UserStandAlone : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Standalone").OnTable(TableNames.UserOptions).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2017_09_17_2200)]
public class SongListDeleted : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Deleted").OnTable(TableNames.SongLists).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2017_07_24_1500)]
public class PVForSongDisabled : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Disabled").OnTable(TableNames.PVsForSongs).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2017_07_15_2300)]
public class EventEndDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("EndDate").OnTable(TableNames.AlbumReleaseEvents).AsDateTime().Nullable();
	}
}

[Migration(2017_07_10_2300)]
public class EventSeriesTags : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("EventSeriesTagUsages")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Count").AsInt32().NotNullable()
			.WithColumn("EventSeries").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEventSeries, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id")
			.WithColumn("Date").AsDateTime().NotNullable();
		Create.Table("EventSeriesTagVotes")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Usage").AsInt64().NotNullable().ForeignKey("EventSeriesTagUsages", "Id").OnDelete(Rule.Cascade)
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id");
		Create.Index("UX_EventSeriesTagUsages").OnTable("EventSeriesTagUsages").OnColumn("EventSeries").Ascending()
			.OnColumn("Tag").Ascending().WithOptions().Unique();
		Create.Index("IX_EventSeriesTagUsages_Tag").OnTable("EventSeriesTagUsages").OnColumn("Tag").Ascending();
	}
}

[Migration(2017_07_10_2100)]
public class EntryReportStatus : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Status").OnTable(TableNames.EntryReports).AsString(50).NotNullable().WithDefaultValue("Open");
		Create.Column("ClosedBy").OnTable(TableNames.EntryReports).AsInt32().Nullable().ForeignKey(TableNames.Users, "Id").OnDelete(Rule.SetNull);
	}
}

[Migration(2017_07_07_2100)]
public class ReplaceEventIndex : Migration
{
	public override void Up()
	{
		Delete.Index("IX_AlbumReleaseEvents_Name").OnTable(TableNames.AlbumReleaseEvents);
		Create.Index("IX_EventNames_Value").OnTable(TableNames.EventNames).OnColumn("Value").Unique();
	}

	public override void Down()
	{
		Delete.Index("IX_EventNames_Value").OnTable(TableNames.EventNames);
		Create.Index("IX_AlbumReleaseEvents_Name").OnTable(TableNames.AlbumReleaseEvents).OnColumn("EnglishName").Unique();
	}
}

[Migration(2017_06_19_2000)]
public class ArtistsForEvents : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("ArtistsForEvents")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Artist").AsInt32().Nullable().ForeignKey(TableNames.Artists, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Event").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade).Indexed("IX_ArtistsForEvents_Event")
			.WithColumn("Name").AsString(250).Nullable()
			.WithColumn("Roles").AsInt32().NotNullable();
	}
}

[Migration(2017_06_15_2100)]
public class EventReports : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Table(TableNames.EntryReports).AddColumn("Event").AsInt32().Nullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade);
	}
}

[Migration(2017_06_13_2200)]
public class PVCreatedBy : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CreatedBy").OnTable(TableNames.PVsForSongs).AsInt32().Nullable().ForeignKey(TableNames.Users, "Id").OnDelete(Rule.SetNull);
	}
}

[Migration(2017_06_05_1800)]
public class EventTags : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("EventTagUsages")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Count").AsInt32().NotNullable()
			.WithColumn("[Event]").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id")
			.WithColumn("Date").AsDateTime().NotNullable();
		Create.Table("EventTagVotes")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Usage").AsInt64().NotNullable().ForeignKey("EventTagUsages", "Id")
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id");
	}
}

[Migration(2017_05_01_1700)]
public class PVsForEvents : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.PVsForEvents)
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Author").AsString(100).NotNullable()
			.WithColumn("[Event]").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").Indexed()
			.WithColumn("Name").AsString(200).NotNullable()
			.WithColumn("PVId").AsString(255).NotNullable()
			.WithColumn("PVType").AsString(20).NotNullable()
			.WithColumn("Service").AsString(20).NotNullable()
			.WithColumn("ExtendedMetadataJson").AsString(int.MaxValue).Nullable();
	}
}

[Migration(2017_04_30_2000)]
public class PVExtendedMetadata : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ExtendedMetadataJson").OnTable(TableNames.PVsForSongs).AsString(int.MaxValue).Nullable();
		Create.Column("ExtendedMetadataJson").OnTable(TableNames.PVsForAlbums).AsString(int.MaxValue).Nullable();
	}
}

[Migration(2017_04_30_1600)]
public class ReleaseEventCreateDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CreateDate").OnTable(TableNames.AlbumReleaseEvents).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

[Migration(2017_04_20_2000)]
public class TranslatedEventName : Migration
{
	public override void Up()
	{
		// Event series
		Rename.Table("AlbumReleaseEventSeriesAliases").To(TableNames.EventSeriesNames);
		Rename.Column("[Name]").OnTable(TableNames.EventSeriesNames).To("Value"); // Note: must NOT use brackets in column name here

		Alter.Table(TableNames.EventSeriesNames)
			.AlterColumn("[Value]").AsString(255).NotNullable()
			.AddColumn("Language").AsString(16).NotNullable().WithDefaultValue("Unspecified"); // Assume existing aliases are unspecified language, can be changed

		Rename.Column("[Name]").OnTable(TableNames.AlbumReleaseEventSeries).To("EnglishName"); // Assume existing names are English, can be changed
		Alter.Table(TableNames.AlbumReleaseEventSeries)
			.AddColumn("DefaultNameLanguage").AsString(20).NotNullable().WithDefaultValue("English")
			.AddColumn("JapaneseName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.AddColumn("RomajiName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.AddColumn("AdditionalNamesString").AsString(1024).NotNullable().WithDefaultValue(string.Empty);

		Execute.Sql($"UPDATE {TableNames.AlbumReleaseEventSeries} SET JapaneseName = EnglishName, RomajiName = EnglishName");
		Execute.Sql($"INSERT INTO {TableNames.EventSeriesNames} (Series, Language, Value) SELECT Id, 'English', EnglishName FROM {TableNames.AlbumReleaseEventSeries}");

		// Events
		Create.Table(TableNames.EventNames)
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("[Event]").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Language").AsString(16).NotNullable()
			.WithColumn("Value").AsString(255).NotNullable();

		Rename.Column("[Name]").OnTable(TableNames.AlbumReleaseEvents).To("EnglishName");
		Alter.Table(TableNames.AlbumReleaseEvents)
			.AddColumn("DefaultNameLanguage").AsString(20).NotNullable().WithDefaultValue("English")
			.AddColumn("JapaneseName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.AddColumn("RomajiName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.AddColumn("AdditionalNamesString").AsString(1024).NotNullable().WithDefaultValue(string.Empty);

		Execute.Sql($"UPDATE {TableNames.AlbumReleaseEvents} SET JapaneseName = EnglishName, RomajiName = EnglishName");
		Execute.Sql($"INSERT INTO {TableNames.EventNames} ([Event], Language, Value) SELECT Id, 'English', EnglishName FROM {TableNames.AlbumReleaseEvents}");
	}

	public override void Down()
	{
	}
}

[Migration(2017_04_15_2100)]
public class EventSeriesStatus : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Status").OnTable(TableNames.AlbumReleaseEventSeries).AsString(10).NotNullable().WithDefaultValue("Finished");
	}
}

[Migration(2017_04_13_2200)]
public class EventDeletionAndSeriesCategory : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Category").OnTable(TableNames.AlbumReleaseEventSeries).AsString(30).NotNullable().WithDefaultValue("Unspecified");
		Create.Column("Deleted").OnTable(TableNames.AlbumReleaseEventSeries).AsBoolean().NotNullable().WithDefaultValue(false);
		Create.Column("Deleted").OnTable(TableNames.AlbumReleaseEvents).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(2017_04_13_2100)]
public class EventStatusAndCategory : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Status").OnTable(TableNames.AlbumReleaseEvents).AsString(10).NotNullable().WithDefaultValue("Finished");
		Create.Column("Category").OnTable(TableNames.AlbumReleaseEvents).AsString(30).NotNullable().WithDefaultValue("Unspecified");
	}
}

[Migration(2017_04_10_2100)]
public class TagTargetTypes : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Targets").OnTable(TableNames.Tags).AsInt32().NotNullable().WithDefaultValue(1073741823);
	}
}

[Migration(2017_04_02_2100)]
public class UserOptionStylesheet : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Stylesheet").OnTable(TableNames.UserOptions).AsString(50).Nullable();
	}
}

[Migration(2017_03_29_2100)]
public class EventsForUsers : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("EventsForUsers")
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("RelationshipType").AsString(50).NotNullable()
			.WithColumn("ReleaseEvent").AsInt32().NotNullable().ForeignKey("FK_EventsForUsers_ReleaseEvents", TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade)
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey("FK_EventsForUsers_Users", TableNames.Users, "Id").OnDelete(Rule.Cascade);

		Create.UniqueConstraint("UX_EventsForUsers_ReleaseEvents_Users")
			.OnTable("EventsForUsers")
			.Columns("ReleaseEvent", "[User]");
	}
}

[Migration(2017_03_28_2100)]
public class ReleaseEventComments : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("ReleaseEventComments")
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Author").AsInt32().NotNullable().ForeignKey("FK_ReleaseEventComments_Users", TableNames.Users, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Created").AsDateTime().NotNullable()
			.WithColumn("Message").AsString(4000).NotNullable()
			.WithColumn("ReleaseEvent").AsInt32().NotNullable().ForeignKey("FK_ReleaseEventComments_ReleaseEvents", TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade).Indexed("IX_ReleaseEventComments_ReleaseEvent");
	}
}

[Migration(2017_03_19_2000)]
public class ReleaseEventPictureAndVenue : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PictureMime").OnTable(TableNames.AlbumReleaseEvents).AsString(32).Nullable();
		Create.Column("Venue").OnTable(TableNames.AlbumReleaseEvents).AsString(1000).Nullable();
	}
}

[Migration(2017_03_18_2000)]
public class ReleaseEventSongList : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("SongList").OnTable(TableNames.AlbumReleaseEvents).AsInt32().Nullable().ForeignKey(TableNames.SongLists, "Id").OnDelete(Rule.SetNull);
	}
}

[Migration(2017_02_23_2100)]
public class AlbumPersonalDescription : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PersonalDescriptionText").OnTable(TableNames.Albums).AsString(2000).Nullable();
		Create.Column("PersonalDescriptionAuthor").OnTable(TableNames.Albums).AsInt32().Nullable().ForeignKey(TableNames.Artists, "Id");
	}
}

[Migration(201702192100)]
public class SongPersonalDescription : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PersonalDescriptionText").OnTable(TableNames.Songs).AsString(2000).Nullable();
		Create.Column("PersonalDescriptionAuthor").OnTable(TableNames.Songs).AsInt32().Nullable().ForeignKey(TableNames.Artists, "Id");
	}
}

[Migration(201701122000)]
public class ArtistHit : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("ArtistHits")
			.WithColumn("Id").AsInt64().NotNullable().PrimaryKey().Identity()
			.WithColumn("Artist").AsInt32().NotNullable().ForeignKey(TableNames.Artists, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Agent").AsInt32().NotNullable()
			.WithColumn("[Date]").AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);

		Create.UniqueConstraint("UX_Artist_Agent").OnTable("ArtistHits").Columns("Artist", "Agent");
	}
}

[Migration(201701041900)]
public class TagForUser : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.TagsForUsers)
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id")
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id");

		Create.UniqueConstraint("UX_TagsForUsers_Tag_User").OnTable(TableNames.TagsForUsers)
			.Columns("Tag", "[User]");
	}
}

[Migration(201611131900)]
public class VoicebankReleaseDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ReleaseDate").OnTable(TableNames.Artists).AsDate().Nullable();
	}
}

[Migration(201611052100)]
public class TagMapping : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.TagMappings)
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id")
			.WithColumn("SourceTag").AsString(200).NotNullable();

		Create.Index("IX_TagMappings_Tag_SourceTag").OnTable(TableNames.TagMappings)
			.OnColumn("Tag").Ascending()
			.OnColumn("SourceTag").Ascending()
			.WithOptions().Unique();
	}

	public override void Down()
	{
		Delete.Table(TableNames.TagMappings);
	}
}

[Migration(201610032100)]
public class TagRemoveAliasedTo : Migration
{
	public override void Up()
	{
		Delete.ForeignKey("FK_Tags_Tags").OnTable(TableNames.Tags);
		Delete.Column("AliasedTo").FromTable(TableNames.Tags);
	}

	public override void Down()
	{
		Create.Column("AliasedTo").OnTable(TableNames.Tags).AsInt32().Nullable().ForeignKey(TableNames.Tags, "Id");
	}
}

[Migration(201609272100)]
public class UserNewCryptoAlgo : Migration
{
	public override void Up()
	{
		Alter.Table(TableNames.Users).AlterColumn("Salt").AsString(100).NotNullable();
		Create.Column("PasswordHashAlgorithm").OnTable(TableNames.Users).AsString(20).NotNullable().WithDefaultValue("SHA1");
	}

	public override void Down()
	{
		Alter.Table(TableNames.Users).AlterColumn("Salt").AsInt32().NotNullable();
	}
}

[Migration(201609122300)]
public class LyricsURL : Migration
{
	public override void Up()
	{
		Create.Column("URL").OnTable(TableNames.LyricsForSongs).AsString(255).NotNullable().WithDefaultValue(string.Empty);

		Execute.SqlFormat("UPDATE {0} SET URL = [Source] WHERE [Source] LIKE 'http%' OR [Source] LIKE 'www%'", TableNames.LyricsForSongs);
		Execute.SqlFormat("UPDATE {0} SET [Source] = '' WHERE [Source] LIKE 'http%' OR [Source] LIKE 'www%'", TableNames.LyricsForSongs);
	}

	public override void Down()
	{
		Delete.Column("URL").FromTable(TableNames.LyricsForSongs);
	}
}

[Migration(201609092300)]
public class RemoveLanguageFromLyrics : Migration
{
	public override void Up()
	{
		Delete.Column("Language").FromTable(TableNames.LyricsForSongs);
	}

	public override void Down()
	{
		Create.Column("Language").OnTable(TableNames.LyricsForSongs).AsString(20).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201609071900)]
public class LyricsLanguage : Migration
{
	public override void Up()
	{
		Alter.Table(TableNames.LyricsForSongs).AddColumn("CultureCode").AsString(10).NotNullable().WithDefaultValue(string.Empty);
		Alter.Table(TableNames.LyricsForSongs).AddColumn("TranslationType").AsString(20).NotNullable().WithDefaultValue(string.Empty);

		Execute.SqlFormat("UPDATE {0} SET CultureCode = 'en' WHERE Language = 'English'",
			TableNames.LyricsForSongs);

		Execute.SqlFormat("UPDATE {0} SET TranslationType = CASE WHEN Language = 'Japanese' THEN 'Original' WHEN Language = 'Romaji' THEN 'Romanized' ELSE 'Translation' END",
			TableNames.LyricsForSongs);
	}

	public override void Down()
	{
	}
}

[Migration(201608292120)]
public class TagDescriptionLength : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.Tags).OnColumn("Description");
		Alter.Column("Description").OnTable(TableNames.Tags).AsString(int.MaxValue).NotNullable().WithDefaultValue(string.Empty);
		Delete.DefaultConstraint().OnTable(TableNames.Tags).OnColumn("DescriptionEng");
		Alter.Column("DescriptionEng").OnTable(TableNames.Tags).AsString(int.MaxValue).NotNullable().WithDefaultValue(string.Empty);
	}

	public override void Down() { }
}

[Migration(201608231900)]
public class UserKnownLanguages : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("UserKnownLanguages")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("CultureCode").AsString(10).NotNullable()
			.WithColumn("Proficiency").AsString(15).NotNullable()
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id");
	}
}

[Migration(201608082300)]
public class ArchivedReleaseEventRemoveRedundantFields : Migration
{
	public override void Up()
	{
		Delete.Column("Date").FromTable(TableNames.ArchivedEventVersions);
		Delete.Column("Description").FromTable(TableNames.ArchivedEventVersions);
		Delete.Column("Name").FromTable(TableNames.ArchivedEventVersions);
		Delete.ForeignKey("FK_ArchivedEventVersions_AlbumReleaseEventSeries").OnTable(TableNames.ArchivedEventVersions);
		Delete.Column("Series").FromTable(TableNames.ArchivedEventVersions);
		Delete.Column("SeriesNumber").FromTable(TableNames.ArchivedEventVersions);
	}

	public override void Down()
	{
	}
}

[Migration(201608082200)]
public class ReleaseEventSeriesVersionHistory : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Version").OnTable(TableNames.AlbumReleaseEventSeries).AsInt32().NotNullable().WithDefaultValue(0);

		Create.Table("ArchivedEventSeriesVersions")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Author").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id")
			.WithColumn("ChangedFields").AsAnsiString(100).NotNullable()
			.WithColumn("CommonEditEvent").AsAnsiString(30).NotNullable()
			.WithColumn("Created").AsDateTime().NotNullable()
			.WithColumn("Data").AsXml().NotNullable()
			.WithColumn("Series").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEventSeries, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Notes").AsString(200).NotNullable()
			.WithColumn("Version").AsInt32().NotNullable();
	}
}

[Migration(201608052200)]
public class AlbumReleaseEventId : Migration
{
	public override void Up()
	{
		Create.Column("ReleaseEvent").OnTable(TableNames.Albums).AsInt32().Nullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.SetNull);

		Execute.Sql($"UPDATE {TableNames.Albums} SET {TableNames.Albums}.ReleaseEvent = re.Id FROM {TableNames.Albums} INNER JOIN {TableNames.AlbumReleaseEvents} re ON ({TableNames.Albums}.ReleaseEventName = re.Name)");

		Delete.Column("ReleaseEventName").FromTable(TableNames.Albums);
	}

	public override void Down()
	{
		Create.Column("ReleaseEventName").OnTable(TableNames.Albums).AsString(50).Nullable().ForeignKey(TableNames.AlbumReleaseEvents, "Name");
		Delete.Column("ReleaseEvent").FromTable(TableNames.Albums);
	}
}

[Migration(201608022200)]
public class ArchivedReleaseEventNotesAndData : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Data]").OnTable(TableNames.ArchivedEventVersions).AsXml().Nullable();
		Create.Column("Notes").OnTable(TableNames.ArchivedEventVersions).AsString(200).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201607231900)]
public class ReleaseEventsForSongs : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ReleaseEvent").OnTable(TableNames.Songs).AsInt32().Nullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id");
	}
}

[Migration(201607072100)]
public class ReleaseEventWebLinks : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("ReleaseEventWebLinks")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Category").AsAnsiString(20).NotNullable()
			.WithColumn("Description").AsString(512).NotNullable()
			.WithColumn("ReleaseEvent").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Url").AsString(512).NotNullable();

		Create.Table("ReleaseEventSeriesWebLinks")
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Category").AsAnsiString(20).NotNullable()
			.WithColumn("Description").AsString(512).NotNullable()
			.WithColumn("ReleaseEventSeries").AsInt32().NotNullable().ForeignKey(TableNames.AlbumReleaseEventSeries, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Url").AsString(512).NotNullable();
	}
}

[Migration(201607061900)]
public class SongListDescriptionExtend : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Column("Description").OnTable(TableNames.SongLists).AsString(4000).NotNullable();
	}
}

[Migration(201607041700)]
public class ArtistForArtistLinkType : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("LinkType").OnTable(TableNames.GroupsForArtists).AsString(20).NotNullable().WithDefaultValue("Group");
	}
}

[Migration(201606232200)]
public class ReleaseEventNameUniqueIndex : AutoReversingMigration
{
	public override void Up()
	{
		Create.Index("IX_AlbumReleaseEvents_Name").OnTable(TableNames.AlbumReleaseEvents).OnColumn("[Name]").Unique();
	}
}

[Migration(201606132100)]
public class TagsHiddenFromSuggestions : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("HideFromSuggestions").OnTable(TableNames.Tags).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(201606041900)]
public class TrashedEntryNotes : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Notes").OnTable(TableNames.TrashedEntries).AsString(200).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201605291900)]
public class OldUserNames : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.OldUsernames)
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("[Date]").AsDateTime().NotNullable()
			.WithColumn("[User]").AsInt32().NotNullable().ForeignKey(TableNames.Users, "Id")
			.WithColumn("OldName").AsString(400).NotNullable();
	}
}

[Migration(201605252100)]
public class TagMergeRecords : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.TagMergeRecords)
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Source").AsInt32().NotNullable()
			.WithColumn("Target").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id");
	}
}

[Migration(201605242300)]
public class TagUsageDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Date]").OnTable(TableNames.AlbumTagUsages).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
		Create.Column("[Date]").OnTable(TableNames.ArtistTagUsages).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
		Create.Column("[Date]").OnTable(TableNames.SongTagUsages).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

[Migration(201605231800)]
public class TagSoftDeleted : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Deleted").OnTable(TableNames.Tags).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(201605172100)]
public class EventCustomName : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("CustomName").OnTable(TableNames.AlbumReleaseEvents).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(201604062130)]
public class SongNotesExtend : Migration
{
	public override void Up()
	{
		Delete.DefaultConstraint().OnTable(TableNames.Songs).OnColumn("Notes");
		Alter.Table(TableNames.Songs).AlterColumn("Notes").AsString(2000).NotNullable().WithDefaultValue("");
	}

	public override void Down()
	{
		Delete.DefaultConstraint().OnTable(TableNames.Songs).OnColumn("Notes");
		Alter.Table(TableNames.Songs).AlterColumn("Notes").AsString(800).NotNullable().WithDefaultValue("");
	}
}

[Migration(201603092000)]
public class UserLanguageCodeExtend : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Table(TableNames.Users).AlterColumn("Language").AsString(10).NotNullable().WithDefaultValue("");
		Alter.Table(TableNames.Users).AlterColumn("[Culture]").AsAnsiString(10).NotNullable();
	}
}

[Migration(201603062100)]
public class TrashedEntryId : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Table(TableNames.TrashedEntries).AddColumn("EntryId").AsInt32().NotNullable().WithDefaultValue(0);
	}
}

[Migration(201603061800)]
public class TagReports : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Table(TableNames.EntryReports).AddColumn("Tag").AsInt32().Nullable().ForeignKey(TableNames.Tags, "Id");
	}
}

[Migration(201603031900)]
public class TagCreateDate : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Table(TableNames.Tags).AddColumn("CreateDate").AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

[Migration(201603031800)]
public class TagAdditionalNamesString : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Table(TableNames.Tags).AddColumn("AdditionalNamesString").AsString(1024).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201602292300)]
public class PVForAlbumPvIdColumnLength : Migration
{
	public override void Up()
	{
		Alter.Table(TableNames.PVsForAlbums).AlterColumn("PVId").AsString(255).NotNullable();
	}

	public override void Down()
	{
		Alter.Table(TableNames.PVsForAlbums).AlterColumn("PVId").AsString(100).NotNullable();
	}
}

[Migration(201602151700)]
public class TagWebLinks : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.TagWebLinks)
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id").OnDelete(Rule.Cascade).Indexed("IX_TagWebLinks")
			.WithColumn("Description").AsString(512).NotNullable()
			.WithColumn("Url").AsString(512).NotNullable();
	}
}

[Migration(201602140100)]
public class SupporterUser : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Supporter").OnTable(TableNames.UserOptions).AsBoolean().NotNullable().WithDefaultValue(false);
	}
}

[Migration(201602082130)]
public class RelatedTags : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.RelatedTags)
			.WithColumn("Id").AsInt32().Identity().PrimaryKey()
			.WithColumn("OwnerTag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id").OnDelete(Rule.Cascade)
			.WithColumn("LinkedTag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id");

		Create.Index("IX_RelatedTags_Tag1_Tag2").OnTable(TableNames.RelatedTags)
			.OnColumn("OwnerTag").Ascending()
			.OnColumn("LinkedTag").Unique();
	}
}

[Migration(201601231630)]
public class RemoveInlineFieldsFromArchivedTags : Migration
{
	public override void Up()
	{
		Delete.Column("CategoryName").FromTable(TableNames.ArchivedTagVersions);
		Delete.Column("Description").FromTable(TableNames.ArchivedTagVersions);
	}

	public override void Down()
	{
		Create.Column("CategoryName").OnTable(TableNames.ArchivedTagVersions).AsString(30).NotNullable().WithDefaultValue(string.Empty);
		Create.Column("Description").OnTable(TableNames.ArchivedTagVersions).AsString(1000).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201601231230)]
public class TranslatedTagDescription : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("DescriptionEng").OnTable(TableNames.Tags).AsString(1000).NotNullable().WithDefaultValue(string.Empty);
	}
}

/// <summary>
/// Add index to ActivityEntries table, Author column. This is used especially on the user profile page.
/// Add unique key between songs and users, in the FavoriteSongsForUsers table. This is a performance as well as integrity improvement.
/// </summary>
[Migration(201601212000)]
public class AddIndicesMigration : Migration
{
	public override void Up()
	{
		Create.Index("IX_ActivityEntries_Author_EditEvent").OnTable(TableNames.ActivityEntries)
			.OnColumn("Author").Ascending()
			.OnColumn("EditEvent").Ascending(); // Include EditEvent column because it's used for filtering

		if (Schema.Table(TableNames.FavoriteSongsForUsers).Index("IX_FavoriteSongsForUsers_3").Exists())
		{
			Delete.Index("IX_FavoriteSongsForUsers_3").OnTable(TableNames.FavoriteSongsForUsers);
		}

		Create.Index("IX_FavoriteSongsForUsers_3").OnTable(TableNames.FavoriteSongsForUsers)
			.OnColumn("[User]").Ascending()
			.OnColumn("Song").Ascending()
			.WithOptions().Unique();
	}

	public override void Down()
	{
		Delete.Index("IX_ActivityEntries_Author_EditEvent").OnTable(TableNames.ActivityEntries);
		Delete.Index("IX_FavoriteSongsForUsers_3").OnTable(TableNames.FavoriteSongsForUsers);
		Create.Index("IX_FavoriteSongsForUsers_3").OnTable(TableNames.FavoriteSongsForUsers)
			.OnColumn("[User]").Ascending()
			.OnColumn("Song").Ascending();
	}
}

/// <summary>
/// Add unique index for AlbumsForUsers table (User, Album). This is used especially on the user profile page.
/// </summary>
[Migration(201601202130)]
public class AlbumForUserUniqueIndex : Migration
{
	public override void Up()
	{
		if (Schema.Table(TableNames.AlbumsForUsers).Index("IX_AlbumsForUsers").Exists())
			Delete.Index("IX_AlbumsForUsers").OnTable(TableNames.AlbumsForUsers);

		Create.Index("IX_AlbumsForUsers").OnTable(TableNames.AlbumsForUsers)
			.OnColumn("[User]").Ascending()
			.OnColumn("Album").Ascending()
			.WithOptions().Unique();
	}

	public override void Down()
	{
		Delete.Index("IX_AlbumsForUsers").OnTable(TableNames.AlbumsForUsers);

		Create.Index("IX_AlbumsForUsers").OnTable(TableNames.AlbumsForUsers).OnColumn("[User]").Ascending();
	}
}

[Migration(201601161800)]
public class TagUsageCount : Migration
{
	public override void Up()
	{
		Create.Column("UsageCount").OnTable(TableNames.Tags).AsInt32().NotNullable().WithDefaultValue(0);

		Execute.SqlFormat(@"UPDATE {0} SET UsageCount = 
				(SELECT COUNT(*) FROM {1} WHERE Tag = {0}.Id) + (SELECT COUNT(*) FROM {2} WHERE Tag = {0}.Id) + (SELECT COUNT(*) FROM {3} WHERE Tag = {0}.Id)",
			TableNames.Tags, TableNames.AlbumTagUsages, TableNames.ArtistTagUsages, TableNames.SongTagUsages);
	}

	public override void Down()
	{
		Delete.Column("UsageCount").FromTable(TableNames.Tags);
	}
}

[Migration(201601101900)]
public class CreateDataForArchivedTagVersion : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("Data").OnTable(TableNames.ArchivedTagVersions).AsXml().Nullable();
	}
}

[Migration(201512182300)]
public class CreateTranslatedTagName : Migration
{
	public override void Up()
	{
		Create.Table(TableNames.TagNames)
			.WithColumn("Id").AsInt32().NotNullable().PrimaryKey().Identity()
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey(TableNames.Tags, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Language").AsString(16).NotNullable()
			.WithColumn("Value").AsString(255).NotNullable().Unique();

		Alter.Table(TableNames.Tags)
			.AddColumn("DefaultNameLanguage").AsString(20).NotNullable().WithDefaultValue("English")
			.AddColumn("JapaneseName").AsString(255).NotNullable().WithDefaultValue(string.Empty)
			.AddColumn("RomajiName").AsString(255).NotNullable().WithDefaultValue(string.Empty);

		Execute.Sql($"UPDATE {TableNames.Tags} SET JapaneseName = EnglishName, RomajiName = EnglishName");
		Execute.Sql($"INSERT INTO {TableNames.TagNames} (Tag, Language, Value) SELECT Id, 'English', EnglishName FROM {TableNames.Tags}");
	}

	public override void Down()
	{
		Delete.Table(TableNames.TagNames);
		Delete.Column("DefaultNameLanguage").FromTable(TableNames.Tags);
		Delete.Column("JapaneseName").FromTable(TableNames.Tags);
		Delete.Column("RomajiName").FromTable(TableNames.Tags);
	}
}

[Migration(201512072000)]
public class RemoveTagName : Migration
{
	public override void Up()
	{
		Delete.Column("[Name]").FromTable(TableNames.Tags);
	}

	public override void Down()
	{
		Create.Column("[Name]").OnTable(TableNames.Tags).AsString(30).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201512011830)]
public class TagPrimaryKey : Migration
{
	private const string PkName = "PK_Tags";
	private const string IxName = "IX_Tags";

	public override void Up()
	{
		Delete.PrimaryKey(PkName).FromTable(TableNames.Tags);
		Create.PrimaryKey(PkName).OnTable(TableNames.Tags).Column("Id");

		Delete.ForeignKey("FK_Tags_Tags").OnTable(TableNames.Tags);
		Delete.ForeignKey("FK_Tags_Tags1").OnTable(TableNames.Tags);
		Delete.ForeignKey("FK_ActivityEntries_Tags").OnTable(TableNames.ActivityEntries);
		Delete.ForeignKey("FK_ArchivedTagVersions_Tags").OnTable(TableNames.ArchivedTagVersions);
		Delete.ForeignKey("FK_ArtistTagUsages_Tags").OnTable(TableNames.ArtistTagUsages);
		Delete.ForeignKey("FK_AlbumTagUsages_Tags").OnTable(TableNames.AlbumTagUsages);
		Delete.ForeignKey("FK_SongTagUsages_Tags").OnTable(TableNames.SongTagUsages);
		Delete.ForeignKey("FK_TagComments_Tags").OnTable(TableNames.TagComments);

		Delete.UniqueConstraint(IxName).FromTable(TableNames.Tags);

		Create.ForeignKey("FK_Tags_Tags").FromTable(TableNames.Tags).ForeignColumn("AliasedTo").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_Tags_Tags1").FromTable(TableNames.Tags).ForeignColumn("Parent").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_ActivityEntries_Tags").FromTable(TableNames.ActivityEntries).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_ArchivedTagVersions_Tags").FromTable(TableNames.ArchivedTagVersions).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_ArtistTagUsages_Tags").FromTable(TableNames.ArtistTagUsages).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_AlbumTagUsages_Tags").FromTable(TableNames.AlbumTagUsages).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_SongTagUsages_Tags").FromTable(TableNames.SongTagUsages).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_TagComments_Tags").FromTable(TableNames.TagComments).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
	}

	public override void Down()
	{
	}
}

[Migration(201511302100)]
public class TagIdReferences : Migration
{
	private void CopyTagNameToId(string tableName, string foreignKeyColumnName, bool nullable = false)
	{
		var tagNameColumn = $"{foreignKeyColumnName}Name";

		Rename.Column(foreignKeyColumnName).OnTable(tableName).To(tagNameColumn);
		Create.Column(foreignKeyColumnName).OnTable(tableName).AsInt32().Nullable();

		// Ex. UPDATE SongTagUsages SET SongTagUsages.Tag = Tags.Id FROM SongTagUsages INNER JOIN Tags ON (SongTagUsages.TagName = Tags.Name)
		Execute.Sql($"UPDATE {tableName} SET {tableName}.{foreignKeyColumnName} = SourceTable.Id FROM {tableName} INNER JOIN {TableNames.Tags} SourceTable ON ({tableName}.{tagNameColumn} = SourceTable.Name)");

		if (!nullable)
			Alter.Column(foreignKeyColumnName).OnTable(tableName).AsInt32().NotNullable();

		Delete.Column(tagNameColumn).FromTable(tableName);
	}

	private void MigrateUsagesTable(string usagesTableName, string entryColumnName)
	{
		var primaryIndexName = $"IX_{usagesTableName}";
		var secondaryIndexname = $"IX_{usagesTableName}_1";
		var foreignKeyName = $"FK_{usagesTableName}_Tags";

		Delete.Index(primaryIndexName).OnTable(usagesTableName);

		if (Schema.Table(usagesTableName).Index(secondaryIndexname).Exists())
		{
			Delete.Index(secondaryIndexname).OnTable(usagesTableName);
		}

		if (Schema.Table(usagesTableName).Constraint(foreignKeyName).Exists())
		{
			Delete.ForeignKey(foreignKeyName).OnTable(usagesTableName);
		}

		CopyTagNameToId(usagesTableName, "Tag");

		Create.Index(primaryIndexName)
			.OnTable(usagesTableName).OnColumn(entryColumnName).Ascending()
			.OnColumn("Tag").Ascending()
			.WithOptions().Unique();
		Create.Index(secondaryIndexname)
			.OnTable(usagesTableName).OnColumn("Tag").Ascending();

		Create.ForeignKey(foreignKeyName)
			.FromTable(usagesTableName).ForeignColumn("Tag")
			.ToTable(TableNames.Tags).PrimaryColumn("Id")
			.OnDelete(Rule.Cascade);
	}

	public override void Up()
	{
		// Tag usages
		MigrateUsagesTable(TableNames.SongTagUsages, "Song");
		MigrateUsagesTable(TableNames.AlbumTagUsages, "Album");
		MigrateUsagesTable(TableNames.ArtistTagUsages, "Artist");

		// Archived versions
		Delete.ForeignKey("FK_ArchivedTagVersions_Tags").OnTable(TableNames.ArchivedTagVersions);
		CopyTagNameToId(TableNames.ArchivedTagVersions, "Tag");
		Create.ForeignKey($"FK_{TableNames.ArchivedTagVersions}_Tags")
			.FromTable(TableNames.ArchivedTagVersions).ForeignColumn("Tag")
			.ToTable(TableNames.Tags).PrimaryColumn("Id")
			.OnDelete(Rule.Cascade);

		// AliasedTo + Parent
		Delete.ForeignKey("FK_Tags_Tags").OnTable(TableNames.Tags);
		Delete.ForeignKey("FK_Tags_Tags1").OnTable(TableNames.Tags);
		CopyTagNameToId(TableNames.Tags, "AliasedTo", true);
		CopyTagNameToId(TableNames.Tags, "Parent", true);
		Create.ForeignKey("FK_Tags_Tags").FromTable(TableNames.Tags).ForeignColumn("AliasedTo").ToTable(TableNames.Tags).PrimaryColumn("Id");
		Create.ForeignKey("FK_Tags_Tags1").FromTable(TableNames.Tags).ForeignColumn("Parent").ToTable(TableNames.Tags).PrimaryColumn("Id");

		// Activity entries
		Delete.ForeignKey("FK_ActivityEntries_Tags").OnTable(TableNames.ActivityEntries);
		CopyTagNameToId(TableNames.ActivityEntries, "Tag", true);
		Create.ForeignKey("FK_ActivityEntries_Tags").FromTable(TableNames.ActivityEntries).ForeignColumn("Tag").ToTable(TableNames.Tags).PrimaryColumn("Id");
	}

	public override void Down()
	{
		// Sorry
	}
}

[Migration(201511261900)]
public class TagEnglishName : Migration
{
	public override void Up()
	{
		Create.Column("EnglishName").OnTable(TableNames.Tags).AsString(100).NotNullable().WithDefaultValue(string.Empty);
		Execute.Sql($"UPDATE {TableNames.Tags} SET EnglishName = Name");
		Create.Index("IX_Tags_EnglishName").OnTable(TableNames.Tags).OnColumn("EnglishName").Unique();
	}

	public override void Down()
	{
		Delete.Column("EnglishName").FromTable(TableNames.Tags);
	}
}

/// <summary>
/// Replace index in tag usages tables with a unique index of entry + tag pair (since that combination is unique).
/// </summary>
[Migration(201511232100)]
public class TagUsagesUniqueIndexes : Migration
{
	private void CreateIndex(string table, string indexName, string entityColumn)
	{
		if (Schema.Table(table).Index(indexName).Exists())
			Delete.Index(indexName).OnTable(table);
		Create.Index(indexName).OnTable(table).OnColumn(entityColumn).Ascending().OnColumn("Tag").Ascending().WithOptions().Unique();
	}

	private void RevertIndex(string table, string indexName, string entityColumn)
	{
		if (Schema.Table(table).Index(indexName).Exists())
			Delete.Index(indexName).OnTable(table);
		Create.Index(indexName).OnTable(table).OnColumn(entityColumn).Ascending();
	}

	public override void Up()
	{
		CreateIndex(TableNames.SongTagUsages, "IX_SongTagUsages", "Song");
		CreateIndex(TableNames.AlbumTagUsages, "IX_AlbumTagUsages", "Album");
		CreateIndex(TableNames.ArtistTagUsages, "IX_ArtistTagUsages", "Artist");
	}

	public override void Down()
	{
		RevertIndex(TableNames.SongTagUsages, "IX_SongTagUsages", "Song");
		RevertIndex(TableNames.AlbumTagUsages, "IX_AlbumTagUsages", "Album");
		RevertIndex(TableNames.ArtistTagUsages, "IX_ArtistTagUsages", "Artist");
	}
}

[Migration(201511151730)]
public class ReleaseEventSeriesPicture : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PictureMime").OnTable(TableNames.AlbumReleaseEventSeries).AsString(32).Nullable();
	}
}

[Migration(201511022300)]
public class UserMessagesIndexReceiver : AutoReversingMigration
{
	public override void Up()
	{
		// Used for checking unread messages
		Create.Index("IX_UserMessages_User").OnTable(TableNames.UserMessages)
			.OnColumn("[User]").Ascending()
			.OnColumn("[Inbox]").Ascending()
			.OnColumn("[Read]").Ascending();
	}
}

[Migration(201510232200)]
public class ArchivedTagNotes : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Notes]").OnTable(TableNames.ArchivedTagVersions).AsString(200).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201510102223)]
public class AlbumDiscProperties : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table(TableNames.AlbumDiscProperties)
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Album").AsInt32().NotNullable()
				.ForeignKey("FK_AlbumDiscProperties_Albums", TableNames.Albums, "Id").OnDelete(Rule.Cascade)
			.WithColumn("DiscNumber").AsInt32().NotNullable()
			.WithColumn("MediaType").AsString(20).NotNullable()
			.WithColumn("[Name]").AsString(200).NotNullable();

		Create.Index("IX_AlbumDiscProperties_Album_DiscNumber").OnTable(TableNames.AlbumDiscProperties)
			.OnColumn("Album").Ascending().OnColumn("DiscNumber").Ascending().WithOptions().Unique();
	}
}

[Migration(201509172250)]
public class UnreadNotificationsToKeepForUser : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("UnreadNotificationsToKeep").OnTable(TableNames.UserOptions).AsInt32().NotNullable().WithDefaultValue(10);
	}
}

[Migration(201509131540)]
public class TagComments : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("TagComments")
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Author").AsInt32().NotNullable().ForeignKey("FK_TagComments_Users", TableNames.Users, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Created").AsDateTime().NotNullable()
			.WithColumn("Message").AsString(4000).NotNullable()
			.WithColumn("Tag").AsInt32().NotNullable().ForeignKey("FK_TagComments_Tags", TableNames.Tags, "Id").OnDelete(Rule.Cascade).Indexed("IX_TagComments_Tag");
	}
}

[Migration(201509062115)]
public class SongListComments : AutoReversingMigration
{
	public override void Up()
	{
		Create.Table("SongListComments")
			.WithColumn("Id").AsInt32().NotNullable().Identity().PrimaryKey()
			.WithColumn("Author").AsInt32().NotNullable().ForeignKey("FK_SongListComments_Users", TableNames.Users, "Id").OnDelete(Rule.Cascade)
			.WithColumn("Created").AsDateTime().NotNullable()
			.WithColumn("Message").AsString(4000).NotNullable()
			.WithColumn("SongList").AsInt32().NotNullable().ForeignKey("FK_SongListComments_SongLists", TableNames.SongLists, "Id").OnDelete(Rule.Cascade);
	}
}

[Migration(201509032103)]
public class VerifiedArtistForUsers : Migration
{
	private const string Col = "VerifiedArtist";

	public override void Up()
	{
		Create.Column(Col).OnTable(TableNames.Users).AsBoolean().NotNullable().WithDefaultValue(false);

		Execute.Sql("UPDATE usr SET usr.VerifiedArtist = 1 FROM [Users] usr WHERE usr.Id IN (SELECT DISTINCT [User] FROM OwnedArtistsForUsers)");
	}

	public override void Down()
	{
		Delete.Column(Col).FromTable(TableNames.Users);
	}
}

[Migration(201508222100)]
public class CreateInboxesForUserMessages : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[User]").OnTable(TableNames.UserMessages).AsInt32().Nullable()
			.ForeignKey("FK_UserMessages_Users2", TableNames.Users, "Id").OnDelete(Rule.Cascade);

		Create.Column("Inbox").OnTable(TableNames.UserMessages).AsString(16).Nullable();
	}
}

[Migration(201507261300)]
public class CreateDateToSongLists : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[CreateDate]").OnTable(TableNames.SongLists).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

[Migration(201507221700)]
public class AllowCustomTracks : AutoReversingMigration
{
	public override void Up()
	{
		Alter.Column("[Song]").OnTable(TableNames.SongsInAlbums).AsInt32().Nullable();
	}
}

[Migration(201507121800)]
public class EventDateToSongLists : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[EventDate]").OnTable(TableNames.SongLists).AsDate().Nullable();
	}
}

[Migration(201507091400)]
public class DateToRatedSongs : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Date]").OnTable(TableNames.FavoriteSongsForUsers).AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentDateTime);
	}
}

/// <summary>
/// Add Index to 'Deleted' column on 'Albums' table.
/// There's lots of count lookups to albums table that filter by deletion.
/// For example from user stats.
/// </summary>
[Migration(201507040000)]
public class IndexDeletedToAlbums : AutoReversingMigration
{
	public override void Up()
	{
		Create.Index("IX_Albums_Deleted").OnTable(TableNames.Albums)
			.OnColumn("[Deleted]").Ascending().OnColumn("[Id]").Ascending();
	}
}

[Migration(201506272320)]
public class ArchivedSongListVersionNotes : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Status]").OnTable(TableNames.SongLists).AsString(10).NotNullable().WithDefaultValue("Finished");
		Create.Column("[Notes]").OnTable(TableNames.ArchivedSongListVersions).AsString(200).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201505301700)]
public class VersionNumbers : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("[Version]").OnTable(TableNames.AlbumReleaseEvents).AsInt32().NotNullable().WithDefaultValue(0);
		Create.Column("[Version]").OnTable(TableNames.SongLists).AsInt32().NotNullable().WithDefaultValue(0);
		Create.Column("[Version]").OnTable(TableNames.Tags).AsInt32().NotNullable().WithDefaultValue(0);
		Create.Column("[Version]").OnTable(TableNames.ArchivedEventVersions).AsInt32().NotNullable().WithDefaultValue(0);
		Create.Column("[Version]").OnTable(TableNames.ArchivedSongListVersions).AsInt32().NotNullable().WithDefaultValue(0);
		Create.Column("[Version]").OnTable(TableNames.ArchivedTagVersions).AsInt32().NotNullable().WithDefaultValue(0);
	}
}

[Migration(201505301600)]
public class ActivityEntryReleaseEvent : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ReleaseEvent").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_AlbumReleaseEvents", TableNames.AlbumReleaseEvents, "Id").OnDelete(Rule.Cascade);

		Create.Column("ArchivedReleaseEventVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_ArchivedEventVersions", TableNames.ArchivedEventVersions, "Id").OnDelete(Rule.None);
	}
}

[Migration(201505252132)]
public class ActivityEntryTagsAndSongLists : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("SongList").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_SongLists", TableNames.SongLists, "Id").OnDelete(Rule.Cascade);

		Create.Column("Tag").OnTable(TableNames.ActivityEntries).AsString(30).Nullable()
			.ForeignKey("FK_ActivityEntries_Tags", TableNames.Tags, "Name").OnDelete(Rule.Cascade);

		Create.Column("ArchivedSongListVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_ArchivedSongListVersions", TableNames.ArchivedSongListVersions, "Id").OnDelete(Rule.None);

		Create.Column("ArchivedTagVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_ArchivedTagVersions", TableNames.ArchivedTagVersions, "Id").OnDelete(Rule.None);
	}
}


[Migration(201505182200)]
public class ActivityEntryArchivedEntryIds : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ArchivedAlbumVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_ArchivedAlbumVersions", TableNames.ArchivedAlbumVersions, "Id").OnDelete(Rule.None);

		Create.Column("ArchivedArtistVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_ArchivedArtistVersions", TableNames.ArchivedArtistVersions, "Id").OnDelete(Rule.None);

		Create.Column("ArchivedSongVersion").OnTable(TableNames.ActivityEntries).AsInt32().Nullable()
			.ForeignKey("FK_ActivityEntries_ArchivedSongVersions", TableNames.ArchivedSongVersions, "Id").OnDelete(Rule.None);
	}
}

[Migration(201505142300)]
public class SongThumbUrl : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("ThumbUrl").OnTable(TableNames.Songs).AsString(255).Nullable();
	}
}

[Migration(201505101800)]
public class SongPublishDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PublishDate").OnTable(TableNames.Songs).AsDate().Nullable();
	}
}

[Migration(201505092300)]
public class SongPVPublishDate : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("PublishDate").OnTable(TableNames.PVsForSongs).AsDate().Nullable();
	}
}

[Migration(201504302045)]
public class UserLastLoginCulture : AutoReversingMigration
{
	public override void Up()
	{
		Create.Column("LastLoginCulture").OnTable(TableNames.UserOptions).AsString(20).NotNullable().WithDefaultValue(string.Empty);
	}
}

[Migration(201504111700)]
public class EntryReportVersionNumber : AutoReversingMigration
{
	public override void Up()
	{
		if (Schema.Table(TableNames.EntryReports).Column("VersionNumber").Exists())
			return;

		Create.Column("VersionNumber").OnTable(TableNames.EntryReports).AsInt32().Nullable();
	}
}

[Migration(201504012300)]
public class ArtistBaseVoicebankIndex : AutoReversingMigration
{
	public override void Up()
	{
		if (Schema.Table(TableNames.Artists).Index("IX_Artists_BaseVoicebank").Exists())
			return;

		Create.Index("IX_Artists_BaseVoicebank").OnTable(TableNames.Artists).OnColumn("BaseVoicebank").Ascending();
	}
}

[Migration(201502131812)]
public class ExtendCommentTextLength : Migration
{
	private readonly string[] _tables = { "AlbumComments", "ArtistComments", "SongComments", "UserComments" };

	public override void Up()
	{
		foreach (var table in _tables)
		{
			Alter.Column("Message").OnTable(table).AsString(4000);
		}

		Alter.Column("Message").OnTable("DiscussionComments").InSchema("discussions").AsString(4000);
	}

	public override void Down()
	{
		foreach (var table in _tables)
		{
			Alter.Column("Message").OnTable(table).AsString(800);
		}

		Alter.Column("Message").OnTable("DiscussionComments").InSchema("discussions").AsString(800);
	}
}

[Migration(201501271800)]
public class AddDiscussionFolders : AutoReversingMigration
{
	public override void Up()
	{
		var schema = "discussions";

		if (Schema.Schema(schema).Table("DiscussionFolders").Exists())
			return;

		Create.Schema(schema);

		Create.Table("DiscussionFolders").InSchema(schema)
			.WithColumn("[Id]").AsInt32().PrimaryKey("PK_DiscussionFolders").Identity().NotNullable()
			.WithColumn("Deleted").AsBoolean().NotNullable().WithDefaultValue(false)
			.WithColumn("Description").AsString(int.MaxValue).NotNullable().WithDefaultValue(string.Empty)
			.WithColumn("Name").AsString(200).NotNullable()
			.WithColumn("SortIndex").AsInt32().NotNullable().WithDefaultValue(0);

		Create.Table("DiscussionTopics").InSchema(schema)
			.WithColumn("[Id]").AsInt32().PrimaryKey("PK_DiscussionTopics").Identity().NotNullable()
			.WithColumn("Content").AsString(int.MaxValue).NotNullable()
			.WithColumn("[Created]").AsDateTime().NotNullable()
			.WithColumn("Deleted").AsBoolean().NotNullable().WithDefaultValue(false)
			.WithColumn("Locked").AsBoolean().NotNullable().WithDefaultValue(false)
			.WithColumn("Pinned").AsBoolean().NotNullable().WithDefaultValue(false)
			.WithColumn("Name").AsString(200).NotNullable()
			.WithColumn("[Author]").AsInt32().NotNullable().ForeignKey("FK_DiscussionTopics_Users", "dbo", "[Users]", "[Id]").OnDelete(Rule.None)
			.WithColumn("[Folder]").AsInt32().NotNullable().ForeignKey("FK_DiscussionTopics_DiscussionFolders", schema, "[DiscussionFolders]", "[Id]").OnDelete(Rule.Cascade);

		Create.Table("DiscussionComments").InSchema(schema)
			.WithColumn("[Id]").AsInt32().PrimaryKey("PK_DiscussionComments").Identity().NotNullable()
			.WithColumn("AuthorName").AsString(100).NotNullable()
			.WithColumn("[Created]").AsDateTime().NotNullable()
			.WithColumn("Message").AsString(int.MaxValue).NotNullable()
			.WithColumn("[Author]").AsInt32().Nullable().ForeignKey("FK_DiscussionComments_Users", "dbo", "[Users]", "[Id]").OnDelete(Rule.SetNull)
			.WithColumn("[Topic]").AsInt32().NotNullable().ForeignKey("FK_DiscussionComments_DiscussionTopics", schema, "[DiscussionTopics]", "[Id]").OnDelete(Rule.Cascade);
	}
}


/// <summary>
/// #11 add English translated description field.
/// </summary>
[Migration(201501192000)]
public class AddEnglishTranslatedDescriptions : AutoReversingMigration
{
	public override void Up()
	{
		if (Schema.Table("Artists").Column("DescriptionEng").Exists())
			return;

		Create.Column("DescriptionEng").OnTable("Artists").AsString(int.MaxValue).WithDefaultValue(string.Empty);
		Create.Column("DescriptionEng").OnTable("Albums").AsString(int.MaxValue).WithDefaultValue(string.Empty);
		Create.Column("NotesEng").OnTable("Songs").AsString(int.MaxValue).WithDefaultValue(string.Empty);
	}
}

/// <summary>
/// Add ShowChatbox column to UserOptions table
/// </summary>
[Migration(201501232300)]
public class AddShowChatboxForUser : AutoReversingMigration
{
	public override void Up()
	{
		if (Schema.Table("UserOptions").Column("ShowChatbox").Exists())
			return;

		Create.Column("ShowChatbox").OnTable("UserOptions").AsBoolean().WithDefaultValue(true);
	}
}
