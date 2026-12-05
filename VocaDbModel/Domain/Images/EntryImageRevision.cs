namespace VocaDb.Model.Domain.Images;

public static class EntryImageRevision
{
	/// <summary>
	/// Revision for a new picture: the entry version, but higher than the current picture's revision.
	/// A current picture without revision counts as revision 0.
	/// </summary>
	public static int Next(int version, int? currentRevision, bool hasPicture)
	{
		var previous = currentRevision ?? (hasPicture ? 0 : -1);
		return Math.Max(version, previous + 1);
	}
}
