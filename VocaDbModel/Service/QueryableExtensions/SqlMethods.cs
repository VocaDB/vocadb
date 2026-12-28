using System.Text;
using System.Text.RegularExpressions;

namespace VocaDb.Model.Service.QueryableExtensions;

/// <summary>
/// SQL LIKE for LINQ queries.
/// </summary>
/// <remarks>
/// NHibernate translates any method named Like in a class named SqlMethods into SQL LIKE.
/// Unlike <see cref="NHibernate.Linq.SqlMethods"/>, this one also runs in memory,
/// so queries that use it work with the in-memory repositories in the tests.
/// </remarks>
public static class SqlMethods
{
	/// <summary>
	/// Whether <paramref name="value"/> matches the LIKE <paramref name="pattern"/>.
	/// In memory, only <c>%</c>, <c>_</c> and the escape character are supported, and the comparison is case-sensitive.
	/// </summary>
	/// <param name="escapeCharacter">Must be a constant, so that NHibernate can translate it.</param>
	public static bool Like(string? value, string pattern, char escapeCharacter)
	{
		if (value == null)
			return false;

		// \A and \z anchor at the very start and end; $ would also match before a trailing newline.
		var regex = new StringBuilder(@"\A");

		for (var i = 0; i < pattern.Length; i++)
		{
			var c = pattern[i];

			if (c == escapeCharacter && i + 1 < pattern.Length)
				regex.Append(Regex.Escape(pattern[++i].ToString()));
			else if (c == '%')
				regex.Append(".*");
			else if (c == '_')
				regex.Append('.');
			else
				regex.Append(Regex.Escape(c.ToString()));
		}

		regex.Append(@"\z");

		return Regex.IsMatch(value, regex.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant);
	}
}
