using VocaDb.Model.DataContracts.UseCases;
using VocaDb.Model.Domain.Artists;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Songs;
using VocaDb.Model.Domain.Users;
using VocaDb.Tests.TestData;
using VocaDb.Tests.TestSupport;

namespace VocaDb.Tests.DataContracts.UseCases;

[TestClass]
public class EntryWithTagUsagesForApiContractTests
{
	private Song _song = default!;
	private User _verifiedUser = default!;

	[TestInitialize]
	public void SetUp()
	{
		var artist = CreateEntry.Artist(ArtistType.Producer, id: 1);
		_song = CreateEntry.Song(id: 1);
		_song.AddArtist(artist);
		CreateEntry.SongTagUsage(_song, CreateEntry.Tag("rock"), CreateEntry.User(id: 2, name: "Voter"));

		_verifiedUser = CreateEntry.User(id: 3);
		_verifiedUser.AddOwnedArtist(artist);
	}

	private EntryWithTagUsagesForApiContract CreateContract(User viewer) =>
		new(_song, _song.Tags.ActiveUsages, ContentLanguagePreference.Default, new FakePermissionContext(viewer), new FakeUserIconFactory());

	[TestMethod]
	public void VerifiedOwner_CanRemoveButNotSeeVoters()
	{
		var contract = CreateContract(_verifiedUser);

		contract.CanRemoveTagUsages.Should().BeTrue();
		contract.TagUsages.Single().Votes.Should().BeEmpty();
	}

	[TestMethod]
	public void TrustedUser_SeesVoters()
	{
		var contract = CreateContract(CreateEntry.User(id: 4, group: UserGroupId.Trusted));

		contract.TagUsages.Single().Votes.Select(u => u.Name).Should().Equal("Voter");
	}
}
