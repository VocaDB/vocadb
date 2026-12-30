using VocaDb.Model.Helpers;

namespace VocaDb.Model.Service.QueryableExtensions;

/// <summary>
/// Builds patterns for SQL LIKE that match the text literally, on SQL Server and PostgreSQL.
/// Use them with <see cref="SqlMethods.Like"/> and <see cref="EscapeCharacter"/>,
/// which NHibernate renders as <c>LIKE … ESCAPE '\'</c>.
/// </summary>
public static class LikePattern
{
	public const char EscapeCharacter = '\\';

	/// <summary>
	/// Escapes the LIKE wildcards <c>%</c> and <c>_</c>, the SQL Server character class <c>[</c>,
	/// and the escape character itself.
	/// </summary>
	public static string Escape(string text)
	{
		return text
			.Replace(@"\", @"\\")
			.Replace("%", @"\%")
			.Replace("_", @"\_")
			.Replace("[", @"\[");
	}

	public static string StartsWith(string text) => Escape(text) + "%";

	public static string Contains(string text) => "%" + Escape(text) + "%";

	/// <summary>
	/// Like <see cref="StartsWith"/>, for a column normalized with <see cref="NameSearchHelper"/>.
	/// </summary>
	public static string NameStartsWith(string text) => StartsWith(NameSearchHelper.Normalize(text));

	/// <summary>
	/// Like <see cref="Contains"/>, for a column normalized with <see cref="NameSearchHelper"/>.
	/// </summary>
	public static string NameContains(string text) => Contains(NameSearchHelper.Normalize(text));
}
