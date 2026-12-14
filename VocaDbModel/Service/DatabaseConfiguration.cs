#nullable disable

using System.Configuration;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using NHibernate;
using NLog;
using VocaDb.Model.Mapping;
using VocaDb.Model.Mapping.Songs;

namespace VocaDb.Model.Service;

public static class DatabaseConfiguration
{
	private static readonly Logger s_log = LogManager.GetCurrentClassLogger();

	private static string ConnectionStringName => ConfigurationManager.AppSettings["ConnectionStringName"];

	/// <summary>
	/// True when the "DatabaseProvider" app setting is "PostgreSQL". Any other value, or no value, means SQL Server.
	/// </summary>
	public static bool IsPostgres => string.Equals(ConfigurationManager.AppSettings["DatabaseProvider"], "PostgreSQL", StringComparison.OrdinalIgnoreCase);

	public static string DefaultSchema => IsPostgres ? "public" : "dbo";

	private static string GetConnectionString(string connectionStringName)
	{
		return ConfigurationManager.ConnectionStrings[connectionStringName]?.ConnectionString
			?? throw new ArgumentException("Connection string not found: " + connectionStringName);
	}

	public static FluentConfiguration Configure(string connectionStringName = null, bool useSysCache = true)
	{
		var connectionString = GetConnectionString(connectionStringName ?? ConnectionStringName);

		var nhConfig = new NHibernate.Cfg.Configuration();
		IPersistenceConfigurer database;
		if (IsPostgres)
		{
			// The naming strategy must be set before the mappings are added to the configuration.
			nhConfig.SetNamingStrategy(new PostgresNamingStrategy());
			nhConfig.SetProperty(NHibernate.Cfg.Environment.Hbm2ddlKeyWords, "auto-quote");

			database = PostgreSQLConfiguration.PostgreSQL83
				.Driver<NHibernate.Driver.NpgsqlDriver>()
				.ConnectionString(connectionString)
				.MaxFetchDepth(1)
#if !DEBUG
				.UseReflectionOptimizer()
#endif
				;
		}
		else
		{
			database = MsSqlConfiguration.MsSql2012
				.ConnectionString(c => c.Is(connectionString))
				.MaxFetchDepth(1)
				// .ShowSql()
				// .FormatSql()
#if !DEBUG
				.UseReflectionOptimizer()
#endif
				;
		}

		var config = Fluently.Configure(nhConfig)
			.Database(database)
			.Mappings(m => m
				.FluentMappings.AddFromAssemblyOf<SongMap>()
				.Conventions.AddFromAssemblyOf<ClassConventions>()
			)
			.ExposeConfiguration(cfg =>
			{
				cfg.SetProperty(NHibernate.Cfg.Environment.DefaultBatchFetchSize, "20");
			})
			/*.Diagnostics(d => d
				.Enable()
				.OutputToFile("C:\\Temp\\Fluent.txt")
			)*/
			;

		if (useSysCache)
		{
			config
				.Cache(c => c
					.ProviderClass<NHibernate.Caches.SysCache2.SysCacheProvider>()
					.UseSecondLevelCache()
					.UseQueryCache()
				);
		}

		return config;
	}

	public static ISessionFactory BuildSessionFactory(string connectionStringName = null, bool useSysCache = true)
	{
		return BuildSessionFactory(Configure(connectionStringName, useSysCache));
	}

	public static ISessionFactory BuildSessionFactory(FluentConfiguration config)
	{
		try
		{
			return config.BuildSessionFactory();
		}
		catch (ArgumentException x)
		{
			s_log.Fatal(x, "Error while building session factory");
			throw;
		}
		catch (FluentConfigurationException x)
		{
			s_log.Fatal(x, "Error while building session factory");
			throw;
		}
	}
}
