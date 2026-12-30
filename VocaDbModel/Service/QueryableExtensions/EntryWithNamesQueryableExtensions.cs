using System.Linq.Expressions;
using VocaDb.Model.DataContracts;
using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Helpers;
using VocaDb.Model.Service.Helpers;
using VocaDb.Model.Service.Search;

namespace VocaDb.Model.Service.QueryableExtensions;

public static class EntryWithNamesQueryableExtensions
{
	public static IOrderedQueryable<T> OrderByEntryName<T>(this IQueryable<T> criteria, ContentLanguagePreference languagePreference)
		where T : IEntryWithNames
	{
		return FindHelpers.AddNameOrder(criteria, languagePreference);
	}

	public static IOrderedQueryable<T> ThenByEntryName<T>(this IOrderedQueryable<T> criteria, ContentLanguagePreference languagePreference)
		where T : IEntryWithNames
	{
		return FindHelpers.AddNameOrder(criteria, languagePreference);
	}

	public static IQueryable<EntryIdAndName> SelectIdAndName<T>(this IQueryable<T> query, ContentLanguagePreference languagePreference)
		where T : class, IEntryWithNames => languagePreference switch
	{
		ContentLanguagePreference.English => query.Select(a => new EntryIdAndName { Name = a.Names.SortNames.English, Id = a.Id }),
		ContentLanguagePreference.Romaji => query.Select(a => new EntryIdAndName { Name = a.Names.SortNames.Romaji, Id = a.Id }),
		ContentLanguagePreference.Japanese => query.Select(a => new EntryIdAndName { Name = a.Names.SortNames.Japanese, Id = a.Id }),
		_ => query.Select(a => new EntryIdAndName { Name = a.Names.SortNames.Japanese, Id = a.Id }),
	};

	public static IQueryable<EntryBaseContract> SelectEntryBase<T>(this IQueryable<T> query, ContentLanguagePreference languagePreference, EntryType entryType)
		where T : class, IEntryWithNames => languagePreference switch
	{
		ContentLanguagePreference.English => query.Select(a => new EntryBaseContract { DefaultName = a.Names.SortNames.English, Id = a.Id, EntryType = entryType }),
		ContentLanguagePreference.Romaji => query.Select(a => new EntryBaseContract { DefaultName = a.Names.SortNames.Romaji, Id = a.Id, EntryType = entryType }),
		ContentLanguagePreference.Japanese => query.Select(a => new EntryBaseContract { DefaultName = a.Names.SortNames.Japanese, Id = a.Id, EntryType = entryType }),
		_ => query.Select(a => new EntryBaseContract { DefaultName = a.Names.SortNames.Japanese, Id = a.Id, EntryType = entryType }),
	};

	/// <summary>
	/// Filters query by one or more tag names.
	/// The tag has to match at least one of the names.
	/// For empty list of names (or null) nothing is matched.
	/// The name has to be exact match, ignoring case, kana type and width.
	/// </summary>
	/// <param name="query">Query to be filtered. Cannot be null.</param>
	/// <param name="names">List of names to filter by. Can be null or empty, but in that case no tags will be matched.</param>
	/// <returns>Filtered query. Cannot be null.</returns>
	public static IQueryable<TEntry> WhereHasNameGeneric<TEntry, TName>(this IQueryable<TEntry> query, IEnumerable<SearchTextQuery>? names)
		where TEntry : IEntryWithNames<TName> where TName : LocalizedStringWithId
	{
		var list = names?.ToArray() ?? Array.Empty<SearchTextQuery>();

		if (list.Length == 0)
			return query.Where(PredicateBuilder.False<TEntry>());

		// Seed with the first name instead of PredicateBuilder.False
		var predicate = list.Skip(1).Aggregate(WhereHasNameExpression<TEntry, TName>(list[0]), (nameExp, name) => nameExp.Or(WhereHasNameExpression<TEntry, TName>(name)));
		return query.Where(predicate);
	}

	public static Expression<Func<TEntry, bool>> WhereHasNameExpression<TEntry, TName>(SearchTextQuery textQuery) where TEntry
		: IEntryWithNames<TName> where TName : LocalizedStringWithId
	{
		var nameFilter = textQuery.Query;

		switch (textQuery.MatchMode)
		{
			case NameMatchMode.Exact:
				var name = NameSearchHelper.Normalize(nameFilter);
				return m => m.Names.Names.Any(n => n.SearchValue == name);

			case NameMatchMode.Partial:
				var searchPattern = LikePattern.NameContains(nameFilter);
				return m => m.Names.Names.Any(n => SqlMethods.Like(n.SearchValue, searchPattern, LikePattern.EscapeCharacter));

			case NameMatchMode.StartsWith:
				var pattern = LikePattern.NameStartsWith(nameFilter);
				return m => m.Names.Names.Any(n => SqlMethods.Like(n.SearchValue, pattern, LikePattern.EscapeCharacter));

			case NameMatchMode.Words:
				var predicate = textQuery.Words
					.Select(word => LikePattern.NameContains(word))
					.Distinct()
					.Aggregate(PredicateBuilder.True<TEntry>(), (nameExp, wordPattern) => nameExp.And(q => q.Names.Names.Any(n => SqlMethods.Like(n.SearchValue, wordPattern, LikePattern.EscapeCharacter))));
				return predicate;
		}

		return m => true;
	}

	/// <summary>
	/// Filters an entry query by entry name.
	/// </summary>
	/// <param name="query">Entry query. Cannot be null.</param>
	/// <param name="nameFilter">Name filter string. If null or empty, no filtering is done.</param>
	/// <param name="matchMode">Desired mode for matching names.</param>
	/// <param name="words">
	/// List of words for the words search mode. 
	/// Can be null, in which case the words list will be parsed from <paramref name="nameFilter"/>.
	/// </param>
	/// <returns>Filtered query. Cannot be null.</returns>
	/// <typeparam name="TEntry">Entry type.</typeparam>
	/// <typeparam name="TName">Entry name type.</typeparam>
	public static IQueryable<TEntry> WhereHasNameGeneric<TEntry, TName>(this IQueryable<TEntry> query, SearchTextQuery textQuery) where TEntry
		: IEntryWithNames<TName> where TName : LocalizedStringWithId
	{
		if (textQuery.IsEmpty)
			return query;

		var nameFilter = textQuery.Query;
		var expression = WhereHasNameExpression<TEntry, TName>(textQuery);

		return query.Where(expression);
	}
}
