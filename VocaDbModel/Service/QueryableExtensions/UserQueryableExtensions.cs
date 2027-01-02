using VocaDb.Model.Domain.Users;
using VocaDb.Model.Service.Search;

namespace VocaDb.Model.Service.QueryableExtensions;

public static class UserQueryableExtensions
{
	public static IQueryable<User> WhereHasName(this IQueryable<User> query, SearchTextQuery textQuery)
	{
		if (textQuery.IsEmpty)
			return query;

		var name = textQuery.Query.ToLowerInvariant();

		if (textQuery.MatchMode == NameMatchMode.Exact)
			return query.Where(u => u.NameLC == name);

		// Words search doesn't really make sense for usernames, so using partial matching
		var pattern = textQuery.MatchMode == NameMatchMode.StartsWith
			? LikePattern.StartsWith(name)
			: LikePattern.Contains(name);

		return query.Where(u => SqlMethods.Like(u.NameLC, pattern, LikePattern.EscapeCharacter));
	}

	public static IQueryable<User> WhereIsActive(this IQueryable<User> query) => query.Where(u => u.Active);

	public static IQueryable<User> WhereKnowsLanguage(this IQueryable<User> query, string? langCode)
	{
		if (string.IsNullOrEmpty(langCode))
			return query;

		return query.Where(u => u.KnownLanguages.Any(l => l.CultureCode.CultureCode == langCode));
	}
}
