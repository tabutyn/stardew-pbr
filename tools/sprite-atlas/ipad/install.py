"""Install a private local build. Signing, credentials and game inputs stay outside git."""
import argparse
import json
import os
import pathlib
import plistlib
import shutil
import subprocess
import tempfile
import time
import uuid
from urllib.parse import urlsplit

Path = pathlib.Path
atlas = Path(__file__).resolve().parent.parent
cloud = Path.home() / "Library/Application Support/StardewPBR/AtlasCloud"


def run(*args, **options):
    subprocess.run(args, check=True, **options)


def mac(args):
    runtime = cloud / "runtime"
    atlas_app = cloud / "desktop"
    token = cloud / "HOST_TOKEN"
    assert token.is_file() and not token.stat().st_mode & 0o077
    source = atlas / "maps/bin/Release/net8.0"
    page = atlas / "farm-sprite-review.html"
    assert page.is_file() and (source / "CliffAudit.dll").is_file()
    assert (args.content / "Maps/AbandonedJojaMart.xnb").is_file()
    assert (args.dotnet / "dotnet").is_file()
    label = "com.ballrollergames.pbr.spriteatlas"
    config = Path.home() / "Library/LaunchAgents" / (label + ".plist")
    config.parent.mkdir(exist_ok=True)
    domain = "gui/" + str(os.getuid())
    if config.exists():
        subprocess.run(["launchctl", "bootout", domain + "/" + label], check=False)
    # Replace the executable by rename. Overwriting a loaded Mach-O in place
    # can invalidate macOS's cached signature for that inode.
    with tempfile.TemporaryDirectory(dir=cloud) as staging:
        fresh = Path(staging) / "runtime"
        shutil.copytree(args.dotnet, fresh)
        if runtime.exists():
            runtime.rename(Path(staging) / "previous")
        fresh.rename(runtime)
    shutil.copytree(source, atlas_app, dirs_exist_ok=True)
    shutil.copyfile(page, atlas_app / page.name)
    # Keep the map inputs alongside this build, as they are on iPad.
    shutil.copytree(args.content / "Maps", atlas_app / "Maps", dirs_exist_ok=True)
    # The iPad can rebuild with this agent stopped. Only desktop sync uses it.
    with config.open("wb") as out:
        plistlib.dump(dict(Label=label, RunAtLoad=True, KeepAlive=True, ThrottleInterval=20,
            WorkingDirectory=str(atlas_app),
            EnvironmentVariables=dict(ATLAS_WORKER=args.worker, ATLAS_SYNC_DIR=str(cloud)),
            ProgramArguments=[str(runtime / "dotnet"), str(atlas_app / "CliffAudit.dll"),
                              str(atlas_app), "--serve", "47831"],
            StandardOutPath=str(cloud / "Atlas.log"), StandardErrorPath=str(cloud / "Errors.log")), out)
    run("launchctl", "bootstrap", domain, config)


def ipad(args):
    token = cloud / "PAD_TOKEN"
    assert token.is_file() and not token.stat().st_mode & 0o077
    with (args.app / "Info.plist").open("rb") as source:
        manifest = plistlib.load(source)
        bundle = manifest["CFBundleIdentifier"]
        if not manifest.get("UIApplicationSceneManifest"):
            raise SystemExit("The scene manifest is missing. Clean and rebuild before installing.")
    assert bundle.endswith(".pbr.spriteatlas")
    assert (args.app / "Atlas/index.html").is_file()
    assert (args.app / "StardewPBR.Core.dll").is_file()
    ctl = ["xcrun", "devicectl", "device"]
    device = ["--device", args.device]
    domain = device + ["--domain-type", "appDataContainer", "--domain-identifier", bundle]
    run(*ctl, "install", "app", *device, args.app, "--timeout", "180")
    with tempfile.TemporaryDirectory() as temp:
        setup = Path(temp) / "AtlasSetup.json"
        request = uuid.uuid4().hex
        setup.write_text(json.dumps(dict(RequestId=request, Endpoint=args.worker, Token=token.read_text().strip())))
        run(*ctl, "copy", "to", *domain, "--source", setup, "--destination", "Library/Caches/AtlasSetup.json")
        setup.unlink()
        run(*ctl, "process", "launch", *device, "--terminate-existing", bundle)
        for attempt in range(30):
            time.sleep(2)
            receipt = Path(temp) / str(attempt)
            result = subprocess.run(ctl + ["copy", "from"] + domain + ["--source", "Library/Caches/AtlasReady",
                "--destination", str(receipt), "--timeout", "6"], capture_output=True)
            if not result.returncode and receipt.read_text() == request:
                print("iPad imported the connection and opened the local Atlas.")
                return
        raise SystemExit("App installed. No new startup receipt from the device.")


if __name__ == "__main__":
    os.umask(0o077)
    parser = argparse.ArgumentParser()
    parser.add_argument("--worker", required=True)
    sub = parser.add_subparsers(required=True)
    m = sub.add_parser("mac")
    m.add_argument("--content", type=Path, required=True)
    m.add_argument("--dotnet", type=Path, required=True, help="Directory of the standalone .NET 8 runtime")
    m.set_defaults(action=mac)
    p = sub.add_parser("ipad")
    p.add_argument("--device", required=True)
    p.add_argument("--app", type=Path, required=True)
    p.set_defaults(action=ipad)
    args = parser.parse_args()
    url = urlsplit(args.worker)
    if url.scheme != "https" or not url.hostname or url.username or url.query or url.fragment or url.path not in ("", "/"):
        parser.error("Enter the private Worker's HTTPS origin.")
    args.action(args)
