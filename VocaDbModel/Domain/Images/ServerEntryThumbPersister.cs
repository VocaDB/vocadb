using VocaDb.Model.Helpers;
using VocaDb.Model.Utils;

namespace VocaDb.Model.Domain.Images;

/// <summary>
/// Stores entry thumbnails (for album/artist) in the static files folder on the server disk using the newer directory layout
/// where different sizes of images are saved in separate folders (for example /img/Album/mainSmall/39.jpg).
/// </summary>
public class ServerEntryThumbPersister : ServerEntryImagePersisterBase, IEntryThumbPersister, IEntryPictureFilePersister
{
	private readonly string _staticRoot;

	private static string GetDir(ImageSize size) => size switch
	{
		ImageSize.Original => "Orig",
		ImageSize.Thumb => "Thumb",
		ImageSize.SmallThumb => "Small",
		ImageSize.TinyThumb => "Tiny",
		_ => throw new NotSupportedException(),
	};

	private static string GetFileName(IEntryImageInformation picture) => picture.Revision is int revision
		? $"{picture.Id}-{revision}{ImageHelper.GetExtensionFromMime(picture.Mime)}"
		: $"{picture.Id}{ImageHelper.GetExtensionFromMime(picture.Mime)}";

	// A main picture without revision has no file.
	private static bool HasFile(IEntryImageInformation picture) => picture.HasStorageKey();

	// Revision file names are never overwritten, so they don't need the version for caching.
	private static string GetRelativeUrl(IEntryImageInformation picture, ImageSize size)
	{
		var url = $"/img/{picture.EntryType.ToString()}/{picture.Purpose.ToString().ToLowerInvariant()}{GetDir(size)}/{GetFileName(picture)}";
		return (picture.Version > 0 && picture.Revision is null) ? $"{url}?v={picture.Version}" : url;
	}

	public override string GetPath(IEntryImageInformation picture, ImageSize size)
	{
		if (string.IsNullOrEmpty(_staticRoot) || !HasFile(picture))
			return string.Empty;
		var relative = $@"img/{picture.EntryType.ToString()}/{picture.Purpose.ToString().ToLowerInvariant()}{GetDir(size)}/{GetFileName(picture)}";
		return Path.Combine(_staticRoot, relative);
	}

	public ServerEntryThumbPersister()
	{
		_staticRoot = AppConfig.StaticContentPath;
	}

	public override VocaDbUrl GetUrl(IEntryImageInformation picture, ImageSize size) =>
		HasFile(picture) ? new VocaDbUrl(GetRelativeUrl(picture, size), UrlDomain.Static, UriKind.Relative) : VocaDbUrl.Empty;

	public override bool IsSupported(IEntryImageInformation picture, ImageSize size) =>
		picture.EntryType == EntryType.ReleaseEvent ||
		picture.EntryType == EntryType.ReleaseEventSeries ||
		picture.EntryType == EntryType.SongList ||
		picture.EntryType == EntryType.Tag ||
		(
			(picture.EntryType == EntryType.Artist || picture.EntryType == EntryType.Album) &&
			picture.PurposeMainOrUnspecified() &&
			size != ImageSize.Original
		) ||
		(
			(picture.EntryType == EntryType.Artist || picture.EntryType == EntryType.Album) &&
			picture.Purpose == ImagePurpose.Additional
		) ||
		picture.EntryType == EntryType.User;
}
