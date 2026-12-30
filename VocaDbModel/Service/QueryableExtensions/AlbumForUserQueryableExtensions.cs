using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Users;
using VocaDb.Model.Helpers;
using VocaDb.Model.Service.Helpers;
using VocaDb.Model.Service.Search;

namespace VocaDb.Model.Service.QueryableExtensions;

public static class AlbumForUserQueryableExtensions
{
	public static IOrderedQueryable<AlbumForUser> OrderByAlbumName(this IQueryable<AlbumForUser> criteria, ContentLanguagePreference languagePreference) => languagePreference switch
	{
		ContentLanguagePreference.Japanese => criteria.OrderBy(e => e.Album.Names.SortNames.Japanese),
		ContentLanguagePreference.English => criteria.OrderBy(e => e.Album.Names.SortNames.English),
		_ => criteria.OrderBy(e => e.Album.Names.SortNames.Romaji),
	};

	public static IQueryable<AlbumForUser> OrderBy(this IQueryable<AlbumForUser> query, AlbumSortRule sortRule, ContentLanguagePreference languagePreference) => sortRule switch
	{
		AlbumSortRule.Name => OrderByAlbumName(query, languagePreference),
		AlbumSortRule.CollectionCount => query.OrderByDescending(a => a.Album.UserCollections.Count),
		AlbumSortRule.ReleaseDate => query.WhereHasReleaseYear().OrderByReleaseDate(),
		AlbumSortRule.ReleaseDateWithNulls => query.OrderByReleaseDate(),
		AlbumSortRule.AdditionDate => query.OrderByDescending(a => a.Album.CreateDate),
		AlbumSortRule.RatingAverage => query.OrderByDescending(a => a.Album.RatingAverageInt).ThenByDescending(a => a.Album.RatingCount),
		AlbumSortRule.RatingTotal => query.OrderByDescending(a => a.Album.RatingTotal).ThenByDescending(a => a.Album.RatingAverageInt),
		AlbumSortRule.NameThenReleaseDate => OrderByAlbumName(query, languagePreference).ThenBy(a => a.Album.OriginalRelease.ReleaseDate.Year).ThenBy(a => a.Album.OriginalRelease.ReleaseDate.Month).ThenBy(a => a.Album.OriginalRelease.ReleaseDate.Day),
		_ => query,
	};

	public static IQueryable<AlbumForUser> OrderByReleaseDate(this IQueryable<AlbumForUser> query)
	{
		return query
			.OrderByDescending(a => a.Album.OriginalRelease.ReleaseDate.Year)
			.ThenByDescending(a => a.Album.OriginalRelease.ReleaseDate.Month)
			.ThenByDescending(a => a.Album.OriginalRelease.ReleaseDate.Day);
	}

	public static IQueryable<AlbumForUser> WhereHasArtist(this IQueryable<AlbumForUser> query, int artistId)
	{
		if (artistId == 0)
			return query;

		return query.Where(s => s.Album.AllArtists.Any(a => a.Artist.Id == artistId));
	}

	public static IQueryable<AlbumForUser> WhereHasCollectionStatus(this IQueryable<AlbumForUser> query, PurchaseStatus[]? statuses)
	{
		if (statuses == null || !statuses.Any())
			return query;

		if (statuses.Length == 1)
		{
			var s = statuses[0];
			return query.Where(a => a.PurchaseStatus == s);
		}
		else
		{
			return query.Where(a => statuses.Contains(a.PurchaseStatus));
		}
	}

	/// <summary>
	/// Filters a song link query by a name query.
	/// </summary>
	/// <param name="query">Song query. Cannot be null.</param>
	/// <param name="nameFilter">Name filter string. If null or empty, no filtering is done.</param>
	/// <param name="matchMode">Desired mode for matching names.</param>
	/// <param name="words">
	/// List of words for the words search mode. 
	/// Can be null, in which case the words list will be parsed from <paramref name="nameFilter"/>.
	/// </param>
	/// <returns>Filtered query. Cannot be null.</returns>
	public static IQueryable<AlbumForUser> WhereHasName(this IQueryable<AlbumForUser> query, SearchTextQuery textQuery)
	{
		if (textQuery.IsEmpty)
			return query;

		var nameFilter = textQuery.Query;

		var name = NameSearchHelper.Normalize(nameFilter);

		return textQuery.MatchMode switch
		{
			NameMatchMode.Exact => query.Where(m => m.Album.Names.Names.Any(n => n.SearchValue == name)),
			NameMatchMode.Partial => query.WhereAlbumNameIsLike(LikePattern.NameContains(nameFilter)),
			NameMatchMode.StartsWith => query.WhereAlbumNameIsLike(LikePattern.NameStartsWith(nameFilter)),
			NameMatchMode.Words => textQuery.Words.Take(FindHelpers.MaxSearchWords).Aggregate(query, (q, word) => q.WhereAlbumNameIsLike(LikePattern.NameContains(word))),
			_ => query,
		};
	}

	private static IQueryable<AlbumForUser> WhereAlbumNameIsLike(this IQueryable<AlbumForUser> query, string pattern)
	{
		return query.Where(m => m.Album.Names.Names.Any(n => SqlMethods.Like(n.SearchValue, pattern, LikePattern.EscapeCharacter)));
	}

	public static IQueryable<AlbumForUser> WhereHasReleaseDate(this IQueryable<AlbumForUser> criteria)
	{
		return criteria.Where(a => a.Album.OriginalRelease.ReleaseDate.Year != null
			&& a.Album.OriginalRelease.ReleaseDate.Month != null
			&& a.Album.OriginalRelease.ReleaseDate.Day != null);
	}

	public static IQueryable<AlbumForUser> WhereHasReleaseYear(this IQueryable<AlbumForUser> criteria)
	{
		return criteria.Where(a => a.Album.OriginalRelease.ReleaseDate.Year != null);
	}

	public static IQueryable<AlbumForUser> WhereHasReleaseEvent(this IQueryable<AlbumForUser> query, int releaseEventId)
	{
		if (releaseEventId == 0)
			return query;

		return query.Where(s => s.Album.OriginalRelease.ReleaseEvents.Any(e => e.Id == releaseEventId));
	}

	public static IQueryable<AlbumForUser> WhereHasMediaType(this IQueryable<AlbumForUser> query, MediaType? mediaType)
	{
		if (mediaType is null)
			return query;

		return query.Where(m => m.MediaType == mediaType);
	}
}
