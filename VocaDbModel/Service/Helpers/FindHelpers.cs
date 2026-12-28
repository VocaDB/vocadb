using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Globalization;

namespace VocaDb.Model.Service.Helpers;

public static class FindHelpers
{
	public const int MaxSearchWords = 10;

	private static Expression<Func<T, string>> OrderByExpression<T>(ContentLanguagePreference languagePreference) where T : IEntryWithNames =>
		languagePreference switch
		{
			ContentLanguagePreference.Japanese => e => e.Names.SortNames.Japanese,
			ContentLanguagePreference.English => e => e.Names.SortNames.English,
			ContentLanguagePreference.Romaji => e => e.Names.SortNames.Romaji,
			// Note: the Default name field is not mapped to database so we're selecting it here dynamically. There is some small performance penalty.
			_ => e => e.Names.SortNames.DefaultLanguage == ContentLanguageSelection.English
				? e.Names.SortNames.English
				: (e.Names.SortNames.DefaultLanguage == ContentLanguageSelection.Romaji ? e.Names.SortNames.Romaji : e.Names.SortNames.Japanese),
		};

	public static IOrderedQueryable<T> AddNameOrder<T>(IQueryable<T> criteria, ContentLanguagePreference languagePreference) where T : IEntryWithNames
	{
		return criteria.OrderBy(OrderByExpression<T>(languagePreference));
	}

	public static IOrderedQueryable<T> AddNameOrder<T>(IOrderedQueryable<T> criteria, ContentLanguagePreference languagePreference) where T : IEntryWithNames
	{
		return criteria.ThenBy(OrderByExpression<T>(languagePreference));
	}

	/// <summary>
	/// Gets match mode and query for search.
	/// 
	/// Handles short query terms and wildcard searches ("*" in the end).
	/// Will only be applied if the current match mode is Auto.
	/// </summary>
	/// <param name="query">Text query. Can be null or empty.</param>
	/// <param name="matchMode">Current match mode. If Auto, will be set if something else besides Auto.</param>
	/// <param name="defaultMode">Default match mode to be used for normal queries.</param>
	/// <returns>Text query. Wildcard characters are removed. Can be null or empty, if original query is.</returns>
	[return: NotNullIfNotNull(nameof(query))]
	public static string? GetMatchModeAndQueryForSearch(string? query, ref NameMatchMode matchMode, NameMatchMode defaultMode = NameMatchMode.Words)
	{
		if (string.IsNullOrEmpty(query))
			return query;

		query = query.Trim();

		// If name match mode is already decided, there's nothing more to do
		if (matchMode != NameMatchMode.Auto)
			return query;

		if (query.Length > 1 && query.StartsWith("*"))
		{
			matchMode = NameMatchMode.Words;
			return query.Substring(1);
		}

		if (query.Length > 1 && query.EndsWith("*"))
		{
			matchMode = NameMatchMode.StartsWith;
			return query.Substring(0, query.Length - 1);
		}

		if (query.Length > 2 && query.StartsWith("\"") && query.EndsWith("\""))
		{
			matchMode = NameMatchMode.Exact;
			return query.Substring(1, query.Length - 2);
		}

		if (query.Length <= 2)
		{
			matchMode = NameMatchMode.StartsWith;
			return query;
		}

		matchMode = defaultMode;
		return query;
	}

	public static string[] GetQueryWords(string query)
	{
		return query
			.Split(new[] { ' ' }, MaxSearchWords, StringSplitOptions.RemoveEmptyEntries)
			.Distinct()
			.ToArray();
	}
}
