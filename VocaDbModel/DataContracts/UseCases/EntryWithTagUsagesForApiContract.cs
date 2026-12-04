using System.Runtime.Serialization;
using VocaDb.Model.DataContracts.Tags;
using VocaDb.Model.DataContracts.Users;
using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Globalization;
using VocaDb.Model.Domain.Security;
using VocaDb.Model.Domain.Tags;

namespace VocaDb.Model.DataContracts.UseCases;

[DataContract(Namespace = Schemas.VocaDb)]
public sealed record EntryWithTagUsagesForApiContract : IEntryWithIntId
{
	public EntryWithTagUsagesForApiContract(
		IEntryWithStatus entry,
		IEnumerable<TagUsage> tagUsages,
		ContentLanguagePreference languagePreference,
		IUserPermissionContext userContext,
		IUserIconFactory userIconFactory
	)
	{
		CanRemoveTagUsages = EntryPermissionManager.CanRemoveTagUsages(userContext, entry);
		// Verified artists can manage tags on their own entries but must not see who voted.
		var includeVotes = userContext.HasPermission(PermissionToken.RemoveTagUsages);
		TagUsages = tagUsages.Select(u => new TagUsageWithVotesForApiContract(u, languagePreference, userIconFactory, includeVotes)).ToArray();
		DefaultName = entry.DefaultName;
		Id = entry.Id;
	}

	[DataMember]
	public int Id { get; set; }

	[DataMember]
	public string DefaultName { get; init; }

	[DataMember]
	public bool CanRemoveTagUsages { get; init; }

	[DataMember]
	public TagUsageWithVotesForApiContract[] TagUsages { get; init; }
}