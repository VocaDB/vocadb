#nullable disable

using System.Configuration;
using System.Data.Common;
using System.Data.SqlClient;
using System.Text;
using Npgsql;
using NHibernate;
using NHibernate.Tool.hbm2ddl;
using VocaDb.Model.Service;

namespace VocaDb.Tests.TestSupport;

public class TestDatabaseFactory
{
	/// <summary>
	/// Overrides the connection string of the test database. By default it comes from testhost.dll.config.
	/// </summary>
	private const string ConnectionStringVariable = "VOCADB_TEST_CONNECTION";

	/// <summary>
	/// Overrides the "DatabaseProvider" app setting ("SqlServer" or "PostgreSQL") of testhost.dll.config.
	/// </summary>
	private const string ProviderVariable = "VOCADB_TEST_PROVIDER";

	static TestDatabaseFactory()
	{
		var provider = Environment.GetEnvironmentVariable(ProviderVariable);
		if (!string.IsNullOrEmpty(provider))
		{
			ConfigurationManager.AppSettings["DatabaseProvider"] = provider;
		}
	}

	private static string GetConnectionString(string connectionStringName)
	{
		var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
		return !string.IsNullOrEmpty(connectionString)
			? connectionString
			: ConfigurationManager.ConnectionStrings[connectionStringName].ConnectionString;
	}

	private static FluentNHibernate.Cfg.FluentConfiguration Configure(string connectionStringName)
	{
		return DatabaseConfiguration.Configure(connectionStringName, useSysCache: false)
			.ExposeConfiguration(cfg => cfg.SetProperty(NHibernate.Cfg.Environment.ConnectionString, GetConnectionString(connectionStringName)));
	}

	private void RunSql(string connectionStringName, Action<SqlConnection> func)
	{
		var connectionString = GetConnectionString(connectionStringName);

		using var connection = new SqlConnection(connectionString);
		connection.Open();

		func(connection);
	}

	/// <summary>
	/// Creates additional required database schemas.
	/// NHibernate schema export doesn't create any schemas, so only the dbo schema is created by default.
	/// </summary>
	private void CreateSchemas(string connectionString)
	{
		// SQL from http://stackoverflow.com/a/521271 (might be T-SQL specific)
		RunSql(connectionString, connection =>
		{
			new SqlCommand(@"
					IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name = 'mikudb')
					BEGIN
					EXEC('CREATE SCHEMA [mikudb]');
					END
					IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name = 'discussions')
					BEGIN
					EXEC('CREATE SCHEMA [discussions]');
					END
				", connection).ExecuteNonQuery();
		});
	}

	// Drop old database if any, create new schema
	private void RecreateSchema(NHibernate.Cfg.Configuration cfg, string connectionStringName)
	{
#if !DEBUG
		return;
#endif

		bool writeOutput = false;

		RunSql(connectionStringName, connection =>
		{
			// NH schema export does not correctly drop all constraints
			// SQL from http://stackoverflow.com/a/26348027
			new SqlCommand(@"
					exec sp_MSforeachtable ""declare @name nvarchar(max); set @name = parsename('?', 1); exec sp_MSdropconstraints @name"";
				", connection).ExecuteNonQuery();

			var export = new SchemaExport(cfg);
			if (writeOutput)
			{
				using var writer = new StreamWriter(@"C:\Temp\vdb.sql");
				export.Execute(false, true, false, connection, writer);
			}
			else
			{
				export.Execute(false, true, false, connection, null);
			}
		});
	}

	private void RecreatePostgresSchema(NHibernate.Cfg.Configuration cfg, string connectionStringName)
	{
#if !DEBUG
		return;
#endif

		var connectionString = GetConnectionString(connectionStringName);
		using var connection = new NpgsqlConnection(connectionString);
		connection.Open();
		using (var command = new NpgsqlCommand(@"
			DROP SCHEMA IF EXISTS public, dbo, mikudb, discussions CASCADE;
			CREATE SCHEMA public; CREATE SCHEMA mikudb; CREATE SCHEMA discussions;", connection))
		{
			command.ExecuteNonQuery();
		}
		new SchemaExport(cfg).Execute(false, true, false, connection, null);
	}

	/// <summary>
	/// Deletes all rows from all tables and restarts the identity columns, so that the database can be seeded again.
	/// Tests commit their changes, so this is how they are kept apart.
	/// Refuses to run on a database whose name does not contain "test", so a wrong connection string cannot empty a real database.
	/// </summary>
	public static void ClearData(ISessionFactory sessionFactory)
	{
		using var session = sessionFactory.OpenSession();
		var connection = session.Connection;

		if (!connection.Database.Contains("test", StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException($"Refusing to clear database '{connection.Database}': the name of a test database must contain \"test\".");
		}

		var tables = ReadStrings(connection, DatabaseConfiguration.IsPostgres
			? "select quote_ident(schemaname) || '.' || quote_ident(tablename) from pg_tables where schemaname in ('public', 'mikudb', 'discussions')"
			: "select quotename(s.name) + '.' + quotename(t.name) from sys.tables t join sys.schemas s on s.schema_id = t.schema_id");

		if (tables.Count == 0)
		{
			return;
		}

		if (DatabaseConfiguration.IsPostgres)
		{
			Execute(connection, $"truncate table {string.Join(", ", tables)} restart identity cascade");
			return;
		}

		// SQL Server cannot truncate tables that foreign keys refer to. Delete with the constraints off,
		// then turn them on again, which also makes them trusted.
		// A table whose identity has never been used must not be reseeded, because its first row would get id 0.
		var usedIdentityTables = ReadStrings(connection, @"
			select quotename(s.name) + '.' + quotename(t.name)
			from sys.tables t
			join sys.schemas s on s.schema_id = t.schema_id
			join sys.identity_columns ic on ic.object_id = t.object_id
			where ic.last_value is not null");

		var sql = new StringBuilder();
		foreach (var table in tables)
		{
			sql.AppendLine($"alter table {table} nocheck constraint all;");
		}

		foreach (var table in tables)
		{
			sql.AppendLine($"delete from {table};");
		}

		foreach (var table in usedIdentityTables)
		{
			sql.AppendLine($"dbcc checkident ('{table}', reseed, 0) with no_infomsgs;");
		}

		foreach (var table in tables)
		{
			sql.AppendLine($"alter table {table} with check check constraint all;");
		}

		Execute(connection, sql.ToString());
	}

	private static List<string> ReadStrings(DbConnection connection, string sql)
	{
		using var command = connection.CreateCommand();
		command.CommandText = sql;
		using var reader = command.ExecuteReader();
		var result = new List<string>();
		while (reader.Read())
		{
			result.Add(reader.GetString(0));
		}

		return result;
	}

	private static void Execute(DbConnection connection, string sql)
	{
		using var command = connection.CreateCommand();
		command.CommandText = sql;
		command.CommandTimeout = 120;
		command.ExecuteNonQuery();
	}

	public ISessionFactory BuildTestSessionFactory()
	{
		var testDatabaseConnectionString = "LocalDB";
		if (DatabaseConfiguration.IsPostgres)
		{
			var pgConfig = Configure(testDatabaseConnectionString);
			pgConfig.ExposeConfiguration(cfg => RecreatePostgresSchema(cfg, testDatabaseConnectionString));
			return DatabaseConfiguration.BuildSessionFactory(pgConfig);
		}

		var config = Configure(testDatabaseConnectionString);

		// Database schemas need to be created BEFORE NHibernate schema export.
		CreateSchemas(testDatabaseConnectionString);

		config.ExposeConfiguration(cfg => RecreateSchema(cfg, testDatabaseConnectionString));

		var fac = DatabaseConfiguration.BuildSessionFactory(config);
		return fac;
	}
}
