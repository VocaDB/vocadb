using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Helpers;
using VocaDb.Model.Service.Search;

namespace VocaDb.Model.Service.QueryableExtensions;

public static class LocalizedStringQueryableExtensions
{
	public const int MaxSearchWords = 10;

	public static IQueryable<T> WhereEntryNameIs<T>(this IQueryable<T> query, SearchTextQuery textQuery)
		where T : LocalizedStringWithId
	{
		if (textQuery.IsEmpty)
			return query;

		var nameFilter = textQuery.Query;

		switch (textQuery.MatchMode)
		{
			case NameMatchMode.Exact:
				return query.Where(m => m.Value == nameFilter);

			case NameMatchMode.Partial:
				var searchPattern = LikePattern.Contains(NameSearchHelper.Normalize(nameFilter));
				return query.Where(m => SqlMethods.Like(m.SearchValue, searchPattern, LikePattern.EscapeCharacter));

			case NameMatchMode.StartsWith:
				var pattern = LikePattern.StartsWith(nameFilter);
				return query.Where(m => SqlMethods.Like(m.Value, pattern, LikePattern.EscapeCharacter));

			case NameMatchMode.Words:
				var words = textQuery.Words;

				foreach (var word in words.Take(MaxSearchWords))
				{
					var wordPattern = LikePattern.Contains(NameSearchHelper.Normalize(word));
					query = query.Where(q => SqlMethods.Like(q.SearchValue, wordPattern, LikePattern.EscapeCharacter));
				}

				return query;
		}

		return query;
	}
}
