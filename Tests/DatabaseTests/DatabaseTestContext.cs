#nullable disable

using Autofac;
using VocaDb.Model.Database.Repositories;
using VocaDb.Tests.TestSupport;

namespace VocaDb.Tests.DatabaseTests;

public class DatabaseTestContext<TTarget>
{
	private IContainer Container => TestContainerManager.Container;

	/// <summary>
	/// Runs the test and then restores the database to its seeded state.
	/// The test commits its changes like the application does.
	/// </summary>
	public void RunTest(Action<TTarget> func)
	{
		RunTest<object>(target =>
		{
			func(target);
			return null;
		});
	}

	public async Task RunTestAsync(Func<TTarget, Task> func)
	{
		await RunTestAsync<object>(async target =>
		{
			await func(target);
			return null;
		});
	}

	public TResult RunTest<TResult>(Func<TTarget, TResult> func)
	{
		try
		{
			using var lifetimeScope = Container.BeginLifetimeScope();
			return func(lifetimeScope.Resolve<TTarget>());
		}
		finally
		{
			TestContainerManager.ResetDatabase();
		}
	}

	public async Task<TResult> RunTestAsync<TResult>(Func<TTarget, Task<TResult>> func)
	{
		try
		{
			using var lifetimeScope = Container.BeginLifetimeScope();
			return await func(lifetimeScope.Resolve<TTarget>());
		}
		finally
		{
			TestContainerManager.ResetDatabase();
		}
	}
}

public class DatabaseTestContext : DatabaseTestContext<IDatabaseContext> { }

public static class TestContainerManager
{
	private static void EnsureContainerInitialized()
	{
		lock (ContainerLock)
		{
			if (s_container == null)
			{
				s_container = TestContainerFactory.BuildContainer();
				s_testDatabase = s_container.Resolve<TestDatabase>();
			}
		}
	}

	private static IContainer s_container;
	private const string ContainerLock = "container";
	private static TestDatabase s_testDatabase;

	public static IContainer Container
	{
		get
		{
			EnsureContainerInitialized();
			return s_container;
		}
	}

	/// <summary>
	/// Removes all data saved by a test and seeds the test data again.
	/// </summary>
	public static void ResetDatabase()
	{
		TestDatabase.Reset();
	}

	public static TestDatabase TestDatabase
	{
		get
		{
			EnsureContainerInitialized();
			return s_testDatabase;
		}
	}
}
