using VocaDb.Model.Database.Queries;
using VocaDb.Model.Database.Repositories;
using VocaDb.Model.DataContracts.Users;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Users;
using VocaDb.Model.Service;
using VocaDb.Model.Service.BrandableStrings;
using VocaDb.Model.Service.Exceptions;
using VocaDb.Model.Service.QueryableExtensions;
using VocaDb.Model.Service.Search;
using VocaDb.Model.Service.Security;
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

	private static TestDatabase Db => TestContainerManager.TestDatabase;

	private static UserQueries CreateQueries(IUserRepository repository, FakePermissionContext permissionContext = null)
	{
		return new UserQueries(
			repository,
			permissionContext ?? new FakePermissionContext(),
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

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("Miku")]
	[DataRow("mIKU")]
	public void FindByName_IgnoresCase(string name)
	{
		_context.RunTest(repository =>
		{
			var queries = CreateQueries(repository);

			queries.GetUserByNameNonSensitive(name)?.Id.Should().Be(Db.UserWithEditPermissions.Id);
			queries.GetUserDetailsForApi(name)?.Id.Should().Be(Db.UserWithEditPermissions.Id);
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("mIKU", NameMatchMode.Exact)]
	[DataRow("MI", NameMatchMode.StartsWith)]
	[DataRow("IK", NameMatchMode.Partial)]
	public void SearchByName_IgnoresCase(string name, NameMatchMode matchMode)
	{
		var count = _context.RunTest(repository =>
			repository.HandleQuery(ctx => ctx.Query().WhereHasName(SearchTextQuery.Create(name, matchMode)).Count()));

		count.Should().Be(1);
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	[DataRow("MIKU")]
	[DataRow("MIKU@VocaDB.net")]
	public async Task CheckAuthentication_IgnoresCase(string name)
	{
		await _context.RunTestAsync(async repository =>
		{
			repository.HandleTransaction(ctx =>
			{
				var user = ctx.Load(Db.UserWithEditPermissions.Id);
				user.Options.EmailVerified = true;
				ctx.Update(user);
			});

			var result = await CreateQueries(repository).CheckAuthentication(name, "3939", Hostname, "en-US", delayFailedLogin: false);

			result.IsOk.Should().BeTrue();
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public async Task RequestPasswordReset_IgnoresCase()
	{
		await _context.RunTestAsync(async repository =>
		{
			await CreateQueries(repository).RequestPasswordReset("MIKU", "MIKU@VocaDB.net", string.Empty);

			repository.HandleQuery(ctx => ctx.Query<PasswordResetRequest>().Count()).Should().Be(1);
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public async Task Create_NameOrEmailInUse_IgnoresCase()
	{
		await _context.RunTestAsync(async repository =>
		{
			Task Create(string name, string email) => CreateQueries(repository).Create(
				name, "3939", email, Hostname, userAgent: null, "en-US", TimeSpan.FromMinutes(39), new IPRuleManager(), verifyEmailUrl: string.Empty);

			await Awaiting(() => Create("mIKU", string.Empty)).Should().ThrowAsync<UserNameAlreadyExistsException>();
			await Awaiting(() => Create("Rin", "MIKU@VocaDB.net")).Should().ThrowAsync<UserEmailAlreadyExistsException>();
		});
	}

	[TestMethod]
	[TestCategory(TestCategories.Database)]
	public async Task UpdateUserSettings_NameOrEmailInUse_IgnoresCase()
	{
		await _context.RunTestAsync(async repository =>
		{
			var user = repository.HandleTransaction(ctx => ctx.Save(new User("Rin", "3939", "rin@vocadb.net", PasswordHashAlgorithms.Default)
			{
				CreateDate = DateTime.Now.AddYears(-2),
			}));
			var permissionContext = new FakePermissionContext(new ServerOnlyUserWithPermissionsContract(user, ContentLanguagePreference.Default));

			Task Update(string name, string email) => CreateQueries(repository, permissionContext).UpdateUserSettings(
				new ServerOnlyUpdateUserSettingsForApiContract
				{
					Id = user.Id,
					Name = name,
					Email = email,
					AboutMe = string.Empty,
					Culture = string.Empty,
					Language = string.Empty,
					Location = string.Empty,
					KnownLanguages = [],
					UnreadNotificationsToKeep = 150,
					WebLinks = [],
				},
				pictureData: null);

			await Awaiting(() => Update("mIKU", "rin@vocadb.net")).Should().ThrowAsync<UserNameAlreadyExistsException>();
			await Awaiting(() => Update("Rin", "MIKU@VocaDB.net")).Should().ThrowAsync<UserEmailAlreadyExistsException>();
		});
	}
}
