using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Tags;
using VocaDb.Model.Helpers;

namespace VocaDb.Model.Service.QueryableExtensions;

public static class EntryWithTagsQueryableExtensions
{
	public static IMaybeOrderedQueryable<TEntry> OrderByTagUsage<TEntry, TTagLink>(this IQueryable<TEntry> query, int tagId)
		where TEntry : IEntryWithTags<TTagLink>
		where TTagLink : TagUsage
	{
		if (tagId != 0)
		{
			return MaybeOrderedQueryable.Create(query.OrderByDescending(e => e.Tags.Usages.Where(u => u.Tag.Id == tagId).Sum(u => u.Count)));
		}

		return MaybeOrderedQueryable.Create(query);
	}

	public static IQueryable<TEntry> WhereHasTag<TEntry, TTagLink>(this IQueryable<TEntry> query, string? tagName)
		where TEntry : IEntryWithTags<TTagLink> where TTagLink : TagUsage
	{
		if (string.IsNullOrEmpty(tagName))
			return query;

		var name = NameSearchHelper.Normalize(tagName);
		return query.Where(s => s.Tags.Usages.Any(t => t.Tag.Names.Names.Any(n => n.SearchValue == name)));
	}

	public static IQueryable<TEntry> WhereHasTags<TEntry, TTagLink>(this IQueryable<TEntry> query, string[]? tagNames)
		where TEntry : IEntryWithTags<TTagLink> where TTagLink : TagUsage
	{
		if (tagNames == null || !tagNames.Any())
			return query;

		return tagNames.Aggregate(query, WhereHasTag<TEntry, TTagLink>);
	}

	public static IQueryable<TEntry> WhereHasTag<TEntry, TTagLink>(this IQueryable<TEntry> query, int tagId, bool childTags = false)
		where TEntry : IEntryWithTags<TTagLink>
		where TTagLink : TagUsage
	{
		if (tagId == 0)
			return query;

		if (childTags)
			return query.Where(s => s.Tags.Usages.Any(a => a.Tag.Id == tagId || a.Tag.Parent.Id == tagId || a.Tag.Parent.Parent.Id == tagId || a.Tag.Parent.Parent.Parent.Id == tagId));
		else
			return query.Where(s => s.Tags.Usages.Any(a => a.Tag.Id == tagId));
	}

	/// <summary>
	/// Filter query by one or more tags.
	/// </summary>
	/// <typeparam name="TEntry">Type of query to be filtered.</typeparam>
	/// <typeparam name="TTagLink">Type of tag link.</typeparam>
	/// <param name="query">Query to be filtered. Cannot be null.</param>
	/// <param name="tagIds">List of tag IDs to filter by. All tags need to be present. If null or empty no filtering is done.</param>
	/// <param name="childTags">Whether to search by child tags as well. Maximum of 3 levels will be searched.</param>
	/// <returns>Filtered query. Cannot be null.</returns>
	public static IQueryable<TEntry> WhereHasTags<TEntry, TTagLink>(this IQueryable<TEntry> query, int[]? tagIds, bool childTags = false)
		where TEntry : IEntryWithTags<TTagLink>
		where TTagLink : TagUsage
	{
		if (tagIds == null || !tagIds.Any())
			return query;

		return tagIds.Aggregate(query, (q, t) => WhereHasTag<TEntry, TTagLink>(q, t, childTags));
	}

	public static IQueryable<TEntry> WhereNotHasTag<TEntry, TTagLink>(this IQueryable<TEntry> query, int tagId, bool childTags = false)
		where TEntry : IEntryWithTags<TTagLink>
		where TTagLink : TagUsage
	{
		if (tagId == 0)
			return query;

		if (childTags)
			return query.Where(s => !s.Tags.Usages.Any(a => a.Tag.Id == tagId || a.Tag.Parent.Id == tagId || a.Tag.Parent.Parent.Id == tagId || a.Tag.Parent.Parent.Parent.Id == tagId));
		else
			return query.Where(s => !s.Tags.Usages.Any(a => a.Tag.Id == tagId));
	}

	/// <summary>
	/// Filter query by one or more tags.
	/// </summary>
	/// <typeparam name="TEntry">Type of query to be filtered.</typeparam>
	/// <typeparam name="TTagLink">Type of tag link.</typeparam>
	/// <param name="query">Query to be filtered. Cannot be null.</param>
	/// <param name="tagIds">List of tag IDs to filter by. All tags need to be present. If null or empty no filtering is done.</param>
	/// <param name="childTags">Whether to search by child tags as well. Maximum of 3 levels will be searched.</param>
	/// <returns>Filtered query. Cannot be null.</returns>
	public static IQueryable<TEntry> WhereNotHasTags<TEntry, TTagLink>(this IQueryable<TEntry> query, int[]? tagIds, bool childTags = false)
		where TEntry : IEntryWithTags<TTagLink>
		where TTagLink : TagUsage
	{
		if (tagIds == null || !tagIds.Any())
			return query;

		return tagIds.Aggregate(query, (q, t) => WhereNotHasTag<TEntry, TTagLink>(q, t, childTags));
	}
}
