from pathlib import Path, PurePosixPath
import json
import shutil
import subprocess
import sys
import tempfile

PATCH_DIR = Path(__file__).resolve().parent
GAME_DIR = PATCH_DIR.parent / 'A Game of Thrones The Board Game'
BACKUP_DIR = GAME_DIR / 'UkrainianLocalization_Backup'
LEGACY_BACKUP = GAME_DIR / 'RussianLocalization_Backup'
MANIFEST = PATCH_DIR / 'generated_files.json'
XDELTA = Path(r'C:\Tools\xdelta3\xdelta3.exe')
DATA_PREFIX = 'AGameOfThronesTheBoardGame_Data/'


def safe_target(value):
    if not isinstance(value, str) or not value.startswith(DATA_PREFIX) or '\\' in value:
        raise RuntimeError(f'Unsafe path: {value}')
    parts = value.split('/')
    if any(part in ('', '.', '..') for part in parts) or PurePosixPath(value).is_absolute():
        raise RuntimeError(f'Unsafe path: {value}')
    return value


def read_manifest():
    if not MANIFEST.is_file():
        raise RuntimeError('generated_files.json not found')
    entries = json.loads(MANIFEST.read_text(encoding='utf-8-sig'))
    if not isinstance(entries, list) or not entries:
        raise RuntimeError('Manifest must be a non-empty JSON list')
    patches, new_files, seen = [], [], set()
    for entry in entries:
        safe_target(entry)
        is_patch = entry.endswith('.xdelta')
        target = safe_target(entry[:-7] if is_patch else entry)
        if target in seen:
            raise RuntimeError(f'Duplicate target: {target}')
        seen.add(target)
        if not (PATCH_DIR / entry).is_file():
            raise RuntimeError(f'Missing payload: {entry}')
        (patches if is_patch else new_files).append((entry, target))
    return patches, new_files


def backup_manifest():
    path = BACKUP_DIR / 'installed_files.json'
    if not path.is_file():
        raise RuntimeError('Backup metadata missing. Cannot safely reinstall.')
    data = json.loads(path.read_text(encoding='utf-8'))
    if not isinstance(data, dict) or set(data) != {'patched', 'added'}:
        raise RuntimeError('Invalid backup metadata')
    patched, added = data['patched'], data['added']
    if not isinstance(patched, list) or not isinstance(added, list):
        raise RuntimeError('Invalid backup metadata')
    for target in patched + added:
        safe_target(target)
    if len(set(patched + added)) != len(patched + added):
        raise RuntimeError('Duplicate backup targets')
    return patched, added


def install():
    print('A Game of Thrones - Ukrainian Localization')
    print('-----------------------------------------')
    if not GAME_DIR.is_dir():
        raise RuntimeError(f'Game folder not found: {GAME_DIR}')
    if LEGACY_BACKUP.exists():
        raise RuntimeError('Legacy RussianLocalization_Backup detected. Restore that installation first.')
    patches, new_files = read_manifest()
    if patches and not XDELTA.is_file():
        raise RuntimeError(f'xdelta3.exe not found: {XDELTA}')

    reinstall = BACKUP_DIR.exists()
    old_patched, old_added = backup_manifest() if reinstall else ([], [])
    new_patched = [target for _, target in patches]
    new_added = [target for _, target in new_files]
    if reinstall:
        # All originals needed by the new patch set must exist in the original backup.
        if not set(new_patched).issubset(old_patched):
            raise RuntimeError('New patches target files absent from original backup. Uninstall first.')
        for target in old_patched:
            if not (BACKUP_DIR / target).is_file() or not (GAME_DIR / target).is_file():
                raise RuntimeError(f'Missing backup or installed file: {target}')
        for target in old_added:
            if not (GAME_DIR / target).is_file():
                raise RuntimeError(f'Missing installed file: {target}')
        if set(new_added) & set(old_patched):
            raise RuntimeError('New file conflicts with backed-up original')
        for target in new_added:
            if target not in old_added and (GAME_DIR / target).exists():
                raise RuntimeError(f'Unexpected existing file: {target}')
    else:
        for target in new_patched:
            if not (GAME_DIR / target).is_file():
                raise RuntimeError(f'Original game file missing: {target}')
        for target in new_added:
            if (GAME_DIR / target).exists():
                raise RuntimeError(f'File already exists: {target}. Restore clean game first.')

    with tempfile.TemporaryDirectory() as temp:
        temp = Path(temp)
        staged = temp / 'staged'
        original = temp / 'original'
        current = temp / 'current'
        for entry, target in patches:
            source = (BACKUP_DIR if reinstall else GAME_DIR) / target
            output = staged / target
            output.parent.mkdir(parents=True, exist_ok=True)
            print(f'Verifying: {target}')
            subprocess.run([str(XDELTA), '-d', '-f', '-s', str(source),
                            str(PATCH_DIR / entry), str(output)], check=True)
        for entry, target in new_files:
            output = staged / target
            output.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(PATCH_DIR / entry, output)
        if not reinstall:
            for target in new_patched:
                dest = original / target
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(GAME_DIR / target, dest)
        affected = set(old_patched + old_added + new_patched + new_added)
        existing = set()
        for target in affected:
            src = GAME_DIR / target
            if src.is_file():
                existing.add(target)
                dest = current / target
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(src, dest)
            elif src.exists():
                raise RuntimeError(f'Unexpected non-file: {target}')

        backup_created = False
        try:
            if not reinstall:
                shutil.copytree(original, BACKUP_DIR)
                backup_created = True
            # Previously modified originals that are no longer patched must be restored.
            for target in old_patched:
                if target not in new_patched:
                    shutil.copy2(BACKUP_DIR / target, GAME_DIR / target)
            for target in old_added:
                if target not in new_added:
                    (GAME_DIR / target).unlink()
            for _, target in patches + new_files:
                dest = GAME_DIR / target
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(staged / target, dest)
                print(f'Installed: {target}')
            metadata = {'patched': new_patched, 'added': new_added}
            metadata_temp = BACKUP_DIR / 'installed_files.json.tmp'
            metadata_temp.write_text(json.dumps(metadata, indent=2), encoding='utf-8')
            metadata_temp.replace(BACKUP_DIR / 'installed_files.json')
            (BACKUP_DIR / 'added_files.json').write_text(
                json.dumps(new_added, indent=2), encoding='utf-8')
        except Exception:
            print('Installation failed. Rolling back...')
            errors = []
            for target in affected:
                try:
                    dest = GAME_DIR / target
                    if target in existing:
                        dest.parent.mkdir(parents=True, exist_ok=True)
                        shutil.copy2(current / target, dest)
                    else:
                        dest.unlink(missing_ok=True)
                except Exception as exc:
                    errors.append(f'{target}: {exc}')
            if errors:
                raise RuntimeError(f'Rollback incomplete: {errors}. Backup retained.')
            if backup_created:
                shutil.rmtree(BACKUP_DIR)
            raise
    print('\nSUCCESS! Ukrainian localization installed.' + (' (updated)' if reinstall else ''))
    print(f'Backups: {BACKUP_DIR}')


if __name__ == '__main__':
    try:
        install()
    except Exception as error:
        print(f'\nERROR: {error}')
        sys.exit(1)
