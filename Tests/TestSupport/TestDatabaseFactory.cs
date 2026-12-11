#nullable disable

using System.Configuration;
using System.Data.SqlClient;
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

	public ISessionFactory BuildTestSessionFactory()
	{
		var testDatabaseConnectionString = "LocalDB";
		if (DatabaseConfiguration.IsPostgres)
		{
			// Tests are not rolled back on PostgreSQL yet: NHibernate cannot start its own transaction inside the ambient TransactionScope.
			var pgConfig = Configure(testDatabaseConnectionString);
			pgConfig.ExposeConfiguration(cfg => cfg.SetProperty(NHibernate.Cfg.Environment.TransactionStrategy, typeof(NHibernate.Transaction.AdoNetTransactionFactory).AssemblyQualifiedName));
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
