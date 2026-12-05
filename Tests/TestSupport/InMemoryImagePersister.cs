#nullable disable

using System.Drawing.Imaging;
using System.Net.Mime;
using SixLabors.ImageSharp;
using VocaDb.Model.Domain;
using VocaDb.Model.Domain.Images;
using VocaDb.Model.Helpers;

namespace VocaDb.Tests.TestSupport;

/// <summary>
/// In-memory image persisting system (virtual filesystem), for testing.
/// </summary>
public class InMemoryImagePersisterStore
{
	private readonly Dictionary<string, byte[]> _images = new();

	public VocaDbUrl GetUrl(IEntryImageInformation picture, ImageSize size)
	{
		// For testing it's really doesn't matter if it's absolute or relative, it just needs to be unique.
		var name = picture.Revision is int revision ? $"{picture.Id}-{revision}" : $"{picture.Id}";
		return new VocaDbUrl($"https://static.vocadb.net/img/{picture.EntryType}/{name}/{size}", UrlDomain.Main, System.UriKind.Absolute);
	}

	public Stream GetReadStream(IEntryImageInformation picture, ImageSize size)
	{
		return new MemoryStream(_images[GetUrl(picture, size).Url]);
	}

	public bool HasImage(IEntryImageInformation picture, ImageSize size)
	{
		return _images.ContainsKey(GetUrl(picture, size).Url);
	}

	public void Remove(IEntryImageInformation picture, ImageSize size)
	{
		_images.Remove(GetUrl(picture, size).Url);
	}

	public void Write(IEntryImageInformation picture, ImageSize size, Stream stream)
	{
		var bytes = StreamHelper.ReadStream(stream);

		var url = GetUrl(picture, size).Url;
		_images[url] = bytes;
	}

	public void Write(IEntryImageInformation picture, ImageSize size, Image image)
	{
		using var stream = new MemoryStream();
		image.Save(stream, image.Metadata.DecodedImageFormat);
		Write(picture, size, stream);
	}
}

public abstract class InMemoryImagePersisterBase : IEntryImagePersister
{
	public InMemoryImagePersisterBase() : this(new InMemoryImagePersisterStore()) { }

	public InMemoryImagePersisterBase(InMemoryImagePersisterStore store)
	{
		_store = store;
	}

	private readonly InMemoryImagePersisterStore _store;

	public Stream GetReadStream(IEntryImageInformation picture, ImageSize size) => _store.GetReadStream(picture, size);

	public void Write(IEntryImageInformation picture, ImageSize size, Stream stream) => _store.Write(picture, size, stream);

	public void Write(IEntryImageInformation picture, ImageSize size, Image image) => _store.Write(picture, size, image);

	public VocaDbUrl GetUrl(IEntryImageInformation picture, ImageSize size) => _store.GetUrl(picture, size);

	public bool HasImage(IEntryImageInformation picture, ImageSize size) => _store.HasImage(picture, size);

	public bool Exists(IEntryImageInformation picture, ImageSize size) => _store.HasImage(picture, size);

	public void Remove(IEntryImageInformation picture, ImageSize size) => _store.Remove(picture, size);

	public void Delete(IEntryImageInformation picture, ImageSize size) => _store.Remove(picture, size);

	public abstract bool IsSupported(IEntryImageInformation picture, ImageSize size);
}

public class InMemoryImagePersister : InMemoryImagePersisterBase, IAggregatedEntryImageUrlFactory, IEntryThumbPersister, IEntryPictureFilePersister
{
	public override bool IsSupported(IEntryImageInformation picture, ImageSize size) => true;
}

public class InMemoryEntryThumbPersister : InMemoryImagePersisterBase, IEntryThumbPersister
{
	public InMemoryEntryThumbPersister(InMemoryImagePersisterStore store) : base(store) { }

	public override bool IsSupported(IEntryImageInformation picture, ImageSize size)
	{
		return new ServerEntryThumbPersister().IsSupported(picture, size);
	}
}
