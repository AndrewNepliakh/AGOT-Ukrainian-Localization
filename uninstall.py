from pathlib import Path
import shutil
import sys
import tempfile

from install import GAME_DIR, BACKUP_DIR, LEGACY_BACKUP, backup_manifest


def uninstall():
    print('A Game of Thrones - Ukrainian Localization Uninstaller')
    if LEGACY_BACKUP.exists():
        raise RuntimeError('Legacy RussianLocalization_Backup detected. Use the original uninstaller first.')
    if not BACKUP_DIR.is_dir():
        raise RuntimeError('Ukrainian localization backup not found')
    patched, added = backup_manifest()
    for target in patched:
        if not (BACKUP_DIR / target).is_file():
            raise RuntimeError(f'Missing original backup: {target}')
    for target in added:
        if (GAME_DIR / target).exists() and not (GAME_DIR / target).is_file():
            raise RuntimeError(f'Unexpected non-file: {target}')
    with tempfile.TemporaryDirectory() as temp:
        snapshot = Path(temp)
        existing = set()
        for target in patched + added:
            source = GAME_DIR / target
            if source.is_file():
                existing.add(target)
                dest = snapshot / target
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, dest)
            elif source.exists():
                raise RuntimeError(f'Unexpected non-file: {target}')
        try:
            for target in patched:
                dest = GAME_DIR / target
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(BACKUP_DIR / target, dest)
                print(f'Restored: {target}')
            for target in added:
                (GAME_DIR / target).unlink(missing_ok=True)
                print(f'Removed: {target}')
        except Exception:
            print('Uninstall failed. Rolling back...')
            errors = []
            for target in patched + added:
                try:
                    dest = GAME_DIR / target
                    if target in existing:
                        dest.parent.mkdir(parents=True, exist_ok=True)
                        shutil.copy2(snapshot / target, dest)
                    else:
                        dest.unlink(missing_ok=True)
                except Exception as exc:
                    errors.append(f'{target}: {exc}')
            if errors:
                raise RuntimeError(f'Rollback incomplete: {errors}. Backup retained.')
            raise
    shutil.rmtree(BACKUP_DIR)
    print('\nSUCCESS! Ukrainian localization removed.')


if __name__ == '__main__':
    try:
        uninstall()
    except Exception as error:
        print(f'\nERROR: {error}')
        sys.exit(1)
