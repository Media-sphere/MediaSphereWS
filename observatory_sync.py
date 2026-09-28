import os
import json
import subprocess
import shutil
import zipfile
from datetime import datetime, timezone

# Configuration
MARKETPLACE_REPO = os.getenv("MARKETPLACE_REPO", "user/mediasphere-observatory")
MARKETPLACE_DIR = "observatory-repo"
ALMANAC_FILE = os.path.join(MARKETPLACE_DIR, "almanac.json")
PLUGINS_DIR = os.path.join(MARKETPLACE_DIR, "probes")

def run_command(command, cwd=None):
    print(f"Executing: {' '.join(command)}")
    result = subprocess.run(command, capture_output=True, text=True, cwd=cwd)
    if result.returncode != 0:
        print(f"Error: {result.stderr}")
        return False, result.stderr
    return True, result.stdout

def setup_marketplace():
    pat = os.getenv("MARKETPLACE_PAT")
    repo_url = f"https://x-access-token:{pat}@github.com/{MARKETPLACE_REPO}.git"
    
    if os.path.exists(MARKETPLACE_DIR):
        shutil.rmtree(MARKETPLACE_DIR)
    
    success, _ = run_command(["git", "clone", repo_url, MARKETPLACE_DIR])
    if not success:
        return False
    
    if not os.path.exists(ALMANAC_FILE):
        with open(ALMANAC_FILE, 'w') as f:
            json.dump([], f)
    
    return True

def get_probes():
    probes = []
    for root, dirs, files in os.walk("."):
        if "manifest.json" in files and MARKETPLACE_DIR not in root:
            probes.append(os.path.join(root, "manifest.json"))
    return probes

def build_probe(probe_dir):
    success, _ = run_command(["dotnet", "build", probe_dir, "-c", "Release"])
    return success

def package_probe(probe_dir, probe_id, output_path):
    # Find build output (Release/net*)
    bin_path = os.path.join(probe_dir, "bin", "Release")
    net_dirs = [d for d in os.listdir(bin_path) if d.startswith("net")]
    if not net_dirs:
        return False
    
    source_dir = os.path.join(bin_path, net_dirs[0])
    
    with zipfile.ZipFile(output_path, 'w', zipfile.ZIP_DEFLATED) as zipf:
        for root, dirs, files in os.walk(source_dir):
            for file in files:
                if file != "MediaSphereCore.dll":
                    file_path = os.path.join(root, file)
                    arcname = os.path.relpath(file_path, source_dir)
                    zipf.write(file_path, arcname)
    return True

def sync():
    if not setup_marketplace():
        print("Failed to setup marketplace repo.")
        return

    with open(ALMANAC_FILE, 'r') as f:
        almanac = json.load(f)

    updated = False
    manifest_paths = get_probes()

    for manifest_path in manifest_paths:
        with open(manifest_path, 'r') as f:
            manifest = json.load(f)
        
        probe_id = manifest["id"]
        version = manifest["version"]
        probe_type = manifest["type"]
        probe_dir = os.path.dirname(manifest_path)
        
        # Check if version already exists
        probe_entry = next((p for p in almanac if p["id"] == probe_id), None)
        version_entry = None
        if probe_entry:
            version_entry = next((v for v in probe_entry["versions"] if v["version"] == version), None)
        
        if not version_entry:
            print(f"New version detected for {probe_id}: {version}")
            
            if not build_probe(probe_dir):
                print(f"Failed to build {probe_id}")
                continue
            
            # Marketplace structure: plugins/{type}/{id}/{version}/{id}.zip
            # We use 'probes' instead of 'plugins' in the path for the Observatory
            target_dir = os.path.join(PLUGINS_DIR, probe_type, probe_id)
            version_dir = os.path.join(target_dir, version)
            os.makedirs(version_dir, exist_ok=True)
            
            zip_filename = f"{probe_id}.zip"
            zip_path = os.path.join(version_dir, zip_filename)
            
            if not package_probe(probe_dir, probe_id, zip_path):
                print(f"Failed to package {probe_id}")
                continue
            
            # Handle logo (convention: logo.*)
            for f in os.listdir(probe_dir):
                if f.startswith("logo."):
                    shutil.copy(os.path.join(probe_dir, f), os.path.join(target_dir, f))
                    print(f"Logo updated for {probe_id}")
                    break
            
            # Update almanac
            now = datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")
            version_info = {
                "version": version,
                "minServerVersion": manifest["minServerVersion"],
                "deprecated": manifest.get("deprecated", False),
                "releaseDate": now
            }
            
            if not probe_entry:
                probe_entry = {
                    "id": probe_id,
                    "name": manifest["name"],
                    "description": manifest["description"],
                    "type": probe_type,
                    "latestVersion": version,
                    "versions": [version_info]
                }
                almanac.append(probe_entry)
            else:
                probe_entry["latestVersion"] = version
                probe_entry["versions"].append(version_info)
                # Keep versions sorted? (optional)
                probe_entry["versions"].sort(key=lambda x: x["version"], reverse=True)
            
            updated = True
        else:
            # Version already exists: update metadata if changed in manifest
            metadata_changed = False
            new_deprecated = manifest.get("deprecated", False)
            if version_entry.get("deprecated", False) != new_deprecated:
                print(f"Updating 'deprecated' for {probe_id} v{version}: {version_entry.get('deprecated', False)} -> {new_deprecated}")
                version_entry["deprecated"] = new_deprecated
                metadata_changed = True

            new_min_server = manifest.get("minServerVersion")
            if new_min_server and version_entry.get("minServerVersion") != new_min_server:
                print(f"Updating 'minServerVersion' for {probe_id} v{version}: {version_entry.get('minServerVersion')} -> {new_min_server}")
                version_entry["minServerVersion"] = new_min_server
                metadata_changed = True

            for field in ["name", "description", "type"]:
                if field in manifest and probe_entry.get(field) != manifest[field]:
                    print(f"Updating '{field}' for {probe_id}: '{probe_entry.get(field)}' -> '{manifest[field]}'")
                    probe_entry[field] = manifest[field]
                    metadata_changed = True

            if metadata_changed:
                print(f"Metadata updated for {probe_id} v{version}.")
                updated = True
            else:
                print(f"{probe_id} version {version} already up to date. Skipping.")

    if updated:
        with open(ALMANAC_FILE, 'w') as f:
            json.dump(almanac, f, indent=2)
        
        # Git operations
        run_command(["git", "config", "user.name", "MediaSphere Observatory"], cwd=MARKETPLACE_DIR)
        run_command(["git", "config", "user.email", "observatory@mediasphere.local"], cwd=MARKETPLACE_DIR)
        run_command(["git", "add", "."], cwd=MARKETPLACE_DIR)
        run_command(["git", "commit", "-m", "🌌 Update almanac: New probes deployed to orbit"], cwd=MARKETPLACE_DIR)
        run_command(["git", "push"], cwd=MARKETPLACE_DIR)
        print("Observatory updated successfully.")
    else:
        print("No updates needed for the Observatory.")

if __name__ == "__main__":
    sync()
