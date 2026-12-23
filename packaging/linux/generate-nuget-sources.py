#!/usr/bin/env python3
"""
Writes nuget-sources.json for the Flatpak build, which has no network access.

Restore the Linux app for linux-x64 into an empty packages folder first, then point this script at
that folder; every package found becomes a flatpak-builder "file" source with its SHA-512.

    dotnet restore apps/dotnet/Akarui.Linux/Akarui.Linux.csproj -r linux-x64 --packages /tmp/akarui-packages
    python3 packaging/linux/generate-nuget-sources.py /tmp/akarui-packages packaging/linux/nuget-sources.json
"""
import base64
import hashlib
import json
import pathlib
import sys

NUGET_DOWNLOADS = "https://api.nuget.org/v3-flatcontainer"


def describe_package(package_file: pathlib.Path) -> dict:
    version_folder = package_file.parent
    package_id = version_folder.parent.name
    version = version_folder.name
    sha512 = hashlib.sha512(package_file.read_bytes()).hexdigest()
    download_url = f"{NUGET_DOWNLOADS}/{package_id}/{version}/{package_id}.{version}.nupkg"

    return {
        "type": "file",
        "url": download_url,
        "sha512": sha512,
        "dest": "nuget-sources",
        "dest-filename": f"{package_id}.{version}.nupkg",
    }


def main() -> None:
    packages_folder = pathlib.Path(sys.argv[1])
    output_file = pathlib.Path(sys.argv[2])
    package_files = sorted(packages_folder.glob("*/*/*.nupkg"))
    sources = [describe_package(package_file) for package_file in package_files]

    output_file.write_text(json.dumps(sources, indent=2) + "\n", encoding="utf-8")
    print(f"{len(sources)} packages written to {output_file}")


if __name__ == "__main__":
    main()
