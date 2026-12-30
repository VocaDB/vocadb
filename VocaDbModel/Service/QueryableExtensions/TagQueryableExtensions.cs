using System.Linq.Expressions;
using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Tags;
using VocaDb.Model.Helpers;
using VocaDb.Model.Service.Search;

namespace VocaDb.Model.Service.QueryableExtensions;

/// <summary>
/// Extensions for <see cref="IQueryable{Tag}"/>.
/// </summary>
public static class TagQueryableExtensions
{
	/// <summary>
	/// Order query by <see cref="TagSortRule"/>.
	/// </summary>
	public static IQueryable<Tag> OrderBy(this IQueryable<Tag> query, TagSortRule sortRule, ContentLanguagePreference languagePreference) => sortRule switch
	{
		TagSortRule.AdditionDate => query.OrderByDescending(t => t.CreateDate),
		TagSortRule.Name => query.OrderByEntryName(languagePreference),
		TagSortRule.UsageCount => query.OrderByDescending(t => t.UsageCount),
		_ => query,
	};

	/// <summary>
	/// Order query by <see cref="EntrySortRule"/>.
	/// </summary>
	public static IQueryable<Tag> OrderBy(
		this IQueryable<Tag> query, EntrySortRule sortRule, ContentLanguagePreference languagePreference) => sortRule switch
	{
		EntrySortRule.Name => query.OrderByEntryName(languagePreference),
		EntrySortRule.AdditionDate => query.OrderByDescending(a => a.CreateDate),
		_ => query,
	};

	/// <summary>
	/// Order query by usages of specific entry type.
	/// </summary>
	public static IQueryable<Tag> OrderByUsageCount(this IQueryable<Tag> query, EntryType? usageType)
	{
		Expression<Func<Tag, int>> sortExpression = usageType switch
		{
			null => t => t.UsageCount,
			EntryType.Album => t => t.AllAlbumTagUsages.Count,
			EntryType.Artist => t => t.AllArtistTagUsages.Count,
			EntryType.ReleaseEvent => t => t.AllEventTagUsages.Count,
			EntryType.ReleaseEventSeries => t => t.AllEventSeriesTagUsages.Count,
			EntryType.Song => t => t.AllSongTagUsages.Count,
			EntryType.SongList => t => t.AllSongListTagUsages.Count,
			_ => throw new ArgumentException("Unrecognized sort field: " + usageType),
		};
		return query.OrderByDescending(sortExpression);
	}

	public static IQueryable<Tag> WhereAllowChildren(this IQueryable<Tag> query, bool allowChildren = true)
	{
		if (allowChildren)
			return query;

		return query.Where(t => t.Parent == null);
	}

	public static IQueryable<Tag> WhereHasCategoryName(this IQueryable<Tag> query, string? categoryName)
	{
		return WhereHasCategoryName(query, SearchTextQuery.Create(categoryName, NameMatchMode.Exact));
	}

	public static IQueryable<Tag> WhereHasCategoryName(this IQueryable<Tag> query, SearchTextQuery textQuery)
	{
		if (textQuery.IsEmpty)
			return query;

		if (textQuery.MatchMode == NameMatchMode.Exact)
		{
			var name = NameSearchHelper.Normalize(textQuery.Query);
			return query.Where(t => t.CategoryNameSearchValue == name);
		}

		var pattern = textQuery.MatchMode == NameMatchMode.StartsWith
			? LikePattern.NameStartsWith(textQuery.Query)
			: LikePattern.NameContains(textQuery.Query);

		return query.Where(t => SqlMethods.Like(t.CategoryNameSearchValue, pattern, LikePattern.EscapeCharacter));
	}

	public static IQueryable<Tag> WhereHasName(this IQueryable<Tag> query, SearchTextQuery textQuery)
	{
		return query.WhereHasNameGeneric<Tag, TagName>(textQuery);
	}

	/// <summary>
	/// Filters query by one or more tag names.
	/// The tag has to match at least one of the names.
	/// For empty list of names (or null) nothing is matched.
	/// The name has to be exact match, ignoring case, kana type and width.
	/// </summary>
	/// <param name="query">Query to be filtered. Cannot be null.</param>
	/// <param name="names">List of names to filter by. Can be null or empty, but in that case no tags will be matched.</param>
	/// <returns>Filtered query. Cannot be null.</returns>
	public static IQueryable<Tag> WhereHasName(this IQueryable<Tag> query, params string[]? names)
	{
		names ??= Array.Empty<string>();

		var queries = names.Select(n => SearchTextQuery.Create(n, NameMatchMode.Exact));
		return query.WhereHasNameGeneric<Tag, TagName>(queries);
	}

	public static IQueryable<Tag> WhereHasTarget(this IQueryable<Tag> query, string? target)
	{
		if (target == null || target.StartsWith("songlist:"))
			return query;
		if (target.Contains("releaseeventseries"))
			target = target.Replace("releaseeventseries", "releaseevent");

		return query.Where(t => t.NewTargets.Any(n => n == "all" || n == target || target.StartsWith(n + ':')));
	}
}

public enum TagSortRule
{
	Nothing,
	Name,
	AdditionDate,
	UsageCount
}
