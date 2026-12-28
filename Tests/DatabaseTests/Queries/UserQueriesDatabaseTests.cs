using VocaDb.Model.Database.Queries;
using VocaDb.Model.Database.Repositories;
using VocaDb.Model.Service;
using VocaDb.Model.Service.BrandableStrings;
using VocaDb.Model.Utils.Config;
using VocaDb.Tests.TestSupport;
using VocaDb.Web.Helpers;

namespace VocaDb.Tests.DatabaseTests.Queries;

/// <summary>
/// Database tests for <see cref="UserQueries"/>.
/// </summary>
[TestClass]
public class UserQueriesDatabaseTests
{
	private const string Hostname = "192.0.2.1";

	private readonly DatabaseTestContext<IUserRepository> _context = new();

	private static UserQueries CreateQueries(IUserRepository repository)
	{
		return new UserQueries(
			repository,
			new FakePermissionContext(),
			new FakeEntryLinkFactory(),
			new FakeStopForumSpamClient(),
			new FakeUserMessageMailer(),
			new FakeUserIconFactory(),
			new InMemoryImagePersister(),
			new FakeObjectCache(),
			new BrandableStringsManager(new VdbConfigManager()),
			new EnumTranslations(),
			new FakeDiscordWebhookNotifier(),
			new InMemoryImagePersister()
		);
	}

	private static Task<LoginResult> FailLogin(UserQueries queries, string hostname = Hostname)
	{
		return queries.CheckAuthentication("does_not_exist", "3939", hostname, "en-US", delayFailedLogin: false);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public async Task CheckAuthentication_TooManyFailedLogins()
	{
		await _context.RunTestAsync(async repository =>
		{
			var queries = CreateQueries(repository);

			for (var i = 0; i < 11; i++)
			{
				var result = await FailLogin(queries);
				result.Error.Should().Be(LoginError.NotFound, $"attempt {i + 1} is not rate limited");
			}

			(await FailLogin(queries)).Error.Should().Be(LoginError.TooManyRequests, "the limit is 10 failed logins per hour");
			(await FailLogin(queries, "192.0.2.2")).Error.Should().Be(LoginError.NotFound, "other hosts are not limited");
		});
	}
}
