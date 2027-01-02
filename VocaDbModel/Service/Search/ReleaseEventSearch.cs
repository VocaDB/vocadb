#nullable disable

using System.Text;
using System.Text.RegularExpressions;
using VocaDb.Model.Database.Repositories;
using VocaDb.Model.DataContracts.ReleaseEvents;
using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.ReleaseEvents;
using VocaDb.Model.Helpers;
using VocaDb.Model.Service.QueryableExtensions;

namespace VocaDb.Model.Service.Search;

public class ReleaseEventSearch
{
	private static readonly Regex s_eventNameRegex = new(@"([^\d]+)(\d+)(?:\s(\w+))?");
	private static readonly Regex s_eventNumberRegex = new(@"^(\d+)(?:\s(\w+))?");

	private readonly IDatabaseContext _querySource;

	private IQueryable<T> Query<T>() where T : class, IDatabaseObject
	{
		return _querySource.Query<T>();
	}

	public ReleaseEventSearch(IDatabaseContext querySource)
	{
		_querySource = querySource;
	}

	private ReleaseEventFindResultContract AttemptSeriesMatch(int seriesNameLength, ReleaseEventSeries series, string query, ContentLanguagePreference languagePreference)
	{
		var queryWithoutSeries = query.Remove(0, seriesNameLength).TrimStart();
		var match = s_eventNumberRegex.Match(queryWithoutSeries);

		if (!match.Success)
			return null;

		var seriesNumber = Convert.ToInt32(match.Groups[1].Value);
		var seriesSuffix = (match.Groups.Count >= 3 ? match.Groups[2].Value : string.Empty);
		var lcSuffix = seriesSuffix.ToLowerInvariant();

		var ev = Query<ReleaseEvent>().FirstOrDefault(e => e.Series != null && e.Series.Id == series.Id && e.SeriesNumber == seriesNumber && e.SeriesSuffix.ToLowerInvariant() == lcSuffix);

		if (ev != null)
		{
			return new ReleaseEventFindResultContract(ev, languagePreference);
		}
		else
		{
			return new ReleaseEventFindResultContract(series, languagePreference, seriesNumber, seriesSuffix, query);
		}
	}

	public ReleaseEventFindResultContract Find(string query, ContentLanguagePreference languagePreference)
	{
		if (string.IsNullOrEmpty(query))
			return new ReleaseEventFindResultContract();

		query = query.Trim().Normalize(NormalizationForm.FormKC);   // Replaces fullwidth characters with ASCII

		// Normalizing changes characters but not their positions, because the query is in form KC already.
		var name = NameSearchHelper.Normalize(query);

		// Attempt to match exact name
		var ev = Query<ReleaseEvent>().FirstOrDefault(e => e.Names.Names.Any(n => n.SearchValue == name));

		if (ev != null)
			return new ReleaseEventFindResultContract(ev, languagePreference);

		var startsWithMatches = Query<ReleaseEventSeries>()
			.Where(s => s.Names.Names.Any(a => a.SearchValue != string.Empty && name.IndexOf(a.SearchValue) == 0))
			.ToArray();

		foreach (var startsWithMatch in startsWithMatches)
		{
			foreach (var alias in startsWithMatch.Names.Where(a => name.StartsWith(a.SearchValue, StringComparison.Ordinal)))
			{
				var result = AttemptSeriesMatch(alias.SearchValue.Length, startsWithMatch, query, languagePreference);

				if (result != null)
					return result;
			}
		}

		var match = s_eventNameRegex.Match(query);

		if (match.Success)
		{
			var seriesName = NameSearchHelper.Normalize(match.Groups[1].Value.Trim());
			var seriesNamePattern = LikePattern.Contains(seriesName);
			var seriesNumber = Convert.ToInt32(match.Groups[2].Value);
			var seriesSuffix = (match.Groups.Count >= 4 ? match.Groups[3].Value : string.Empty);
			var lcSuffix = seriesSuffix.ToLowerInvariant();

			// Attempt to match series + series number
			var results = Query<ReleaseEvent>()
				.Where(e => e.SeriesNumber == seriesNumber
					&& e.SeriesSuffix.ToLowerInvariant() == lcSuffix
					&& e.Series.Names.Names.Any(a => (a.SearchValue != string.Empty && seriesName.IndexOf(a.SearchValue) == 0)
						|| SqlMethods.Like(a.SearchValue, seriesNamePattern, LikePattern.EscapeCharacter)))
				.ToArray();

			if (results.Length > 1)
				return new ReleaseEventFindResultContract();

			if (results.Length == 1)
				return new ReleaseEventFindResultContract(results[0], languagePreference);

			// Attempt to match just the series
			var series = Query<ReleaseEventSeries>()
				.FirstOrDefault(s => s.Names.Names.Any(a => (a.SearchValue != string.Empty && seriesName.IndexOf(a.SearchValue) == 0)
					|| SqlMethods.Like(a.SearchValue, seriesNamePattern, LikePattern.EscapeCharacter)));

			if (series != null)
				return new ReleaseEventFindResultContract(series, languagePreference, seriesNumber, seriesSuffix, query);
		}

		var namePattern = LikePattern.Contains(name);
		var events = Query<ReleaseEvent>()
			.Where(e => !e.Deleted && e.Names.Names.Any(n => (n.SearchValue != string.Empty && name.IndexOf(n.SearchValue) >= 0)
				|| SqlMethods.Like(n.SearchValue, namePattern, LikePattern.EscapeCharacter)))
			.Take(2)
			.ToArray();

		if (events.Length != 1)
		{
			return new ReleaseEventFindResultContract(query);
		}

		return new ReleaseEventFindResultContract(events[0], languagePreference);
	}
}
