using System.Text;
using FSG_PushbackCreator.Models;

namespace FSG_PushbackCreator.Services;

public static class TmeStoreArchive
{
	public static byte[] Build(TmeProject project, string? packageName = null)
	{
		var root = PackageNames.Sanitize(packageName ?? project.PackageFolderName);
		project.PackageFolderName = root;

		var zip = new UnixStoreZipBuilder();
		zip.AddDirectory($"{root}/");
		zip.AddDirectory($"{root}/scenery/");
		zip.AddDirectory($"{root}/scenery/airports/");

		foreach (var airport in project.Airports)
		{
			if (airport.IsPoiObjects)
				continue;
			var folder = airport.FolderName;
			if (string.IsNullOrWhiteSpace(folder))
				throw new InvalidOperationException("Every airport needs a 4-character code.");

			zip.AddDirectory($"{root}/scenery/airports/{folder}/");
			var basePath = $"{root}/scenery/airports/{folder}/{folder}";
			zip.AddFile(basePath + ".tsc", Encoding.UTF8.GetBytes(TscWriter.Write(airport)));
			zip.AddFile(basePath + ".wad", Encoding.UTF8.GetBytes(WadWriter.Write(airport)));
			if (TocWriter.ShouldWriteAirportFile(airport))
				zip.AddFile(basePath + ".toc", Encoding.UTF8.GetBytes(TocWriter.Write(airport)));
		}

		var poiRoot = $"{root}/scenery/poi";
		var wrotePoiRoot = false;
		foreach (var airport in project.Airports)
		{
			if (!PoiWriter.ShouldWrite(airport))
				continue;
			if (!wrotePoiRoot)
			{
				zip.AddDirectory($"{poiRoot}/");
				wrotePoiRoot = true;
			}

			var poiFolder = PoiWriter.FolderName(airport);
			zip.AddDirectory($"{poiRoot}/{poiFolder}/");
			foreach (var (relativePath, data) in PoiWriter.Files(airport, etc2Texture: true))
				zip.AddFile($"{poiRoot}/{relativePath}", data);
		}

		return zip.ToArray();
	}
}
