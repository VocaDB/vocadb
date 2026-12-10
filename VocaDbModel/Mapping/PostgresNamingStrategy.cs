using NHibernate.Cfg;
using NHibernate.Util;

namespace VocaDb.Model.Mapping;

/// <summary>
/// Turns the SQL Server style identifiers in the mappings into unquoted lower-case PostgreSQL identifiers:
/// "[Song]" becomes "song". NHibernate quotes reserved words itself ("hbm2ddl.keywords" = "auto-quote").
/// </summary>
public class PostgresNamingStrategy : INamingStrategy
{
	private static string Normalize(string name) => name.Replace("[", "").Replace("]", "").Replace("`", "").ToLowerInvariant();

	public string ClassToTableName(string className) => Normalize(StringHelper.Unqualify(className));
	public string PropertyToColumnName(string propertyName) => Normalize(StringHelper.Unqualify(propertyName));
	public string TableName(string tableName) => Normalize(tableName);
	public string ColumnName(string columnName) => Normalize(columnName);
	public string PropertyToTableName(string className, string propertyName) => Normalize(StringHelper.Unqualify(propertyName));
	public string LogicalColumnName(string columnName, string propertyName) => string.IsNullOrEmpty(columnName) ? StringHelper.Unqualify(propertyName) : columnName;
}
