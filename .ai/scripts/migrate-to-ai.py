#!/usr/bin/env python3
"""
Migrate an existing repo from the old .claude/ structure to the new .ai/ structure.

Old layout:  .claude/ contains everything (settings, patterns, skills, reference, etc.)
New layout:  .claude/ holds only settings.json + settings.local.json
             .ai/     holds all AI context (patterns, skills, reference, progress, etc.)

Usage:
    python migrate-to-ai.py              # dry run — shows what would change
    python migrate-to-ai.py --apply      # apply changes
    python migrate-to-ai.py --apply --no-delete   # migrate but keep .claude/ content

A file in .claude/ is deleted only when the same bytes are in .ai/. A file whose destination has other
content is a conflict: it is listed and kept, and the exit code is 1. Links and junctions are never
followed, written through or deleted. A dry run reports the same conflicts and exit code.
"""

import argparse
import os
import re
import shutil
import sys
from pathlib import Path


# Directories/files that stay in .claude/
KEEP_IN_CLAUDE = {"settings.json", "settings.local.json"}

# Directories to move from .claude/ to .ai/
CONTENT_DIRS = [
    "analysis", "checklists", "completed", "patterns", "plans",
    "progress", "project", "reference", "skills", "tests",
]

# Files at the .claude/ root to move
CONTENT_FILES = ["session-context.md"]

# File extensions to update path references in
TEXT_EXTENSIONS = {".md", ".txt", ".json", ".sh", ".py", ".cs", ".yaml", ".yml"}

# Regex: match .claude/ but NOT:
#  - .claude/settings.json or .claude/settings.local.json (stay in .claude/)
#  - ~/.claude/ (global Claude Code config, unrelated to project)
CLAUDE_PATH_PATTERN = re.compile(r'(?<!~/)\.claude/(?!settings\.json|settings\.local\.json)')


def find_repo_root(start: Path) -> Path:
    """Walk up from start looking for a .claude/ directory."""
    current = start.resolve()
    for parent in [current, *current.parents]:
        if (parent / ".claude").is_dir():
            return parent
    return current


def needs_migration(root: Path) -> bool:
    """Return True if .claude/ has content beyond settings files."""
    claude = root / ".claude"
    if not claude.is_dir():
        return False
    items = {p.name for p in claude.iterdir()}
    return bool(items - KEEP_IN_CLAUDE)


def is_link(path: Path) -> bool:
    """True for a symbolic link or a Windows junction. Neither is followed."""
    if path.is_symlink():
        return True
    is_junction = getattr(path, "is_junction", None)  # Python 3.12+
    if is_junction is not None:
        return bool(is_junction())
    try:
        return bool(getattr(os.lstat(path), "st_file_attributes", 0) & 0x400)  # reparse point
    except OSError:
        return False


def link_on_path(root: Path, path: Path) -> bool:
    """True when any part of path below root is a link."""
    current = root
    for part in path.relative_to(root).parts:
        current = current / part
        if is_link(current):
            return True
    return False


def collect_moves(root: Path) -> tuple[list[tuple[Path, Path]], list[Path]]:
    """Return the (src, dst) pairs to move and the links under .claude/, which are left alone."""
    claude = root / ".claude"
    ai = root / ".ai"
    moves: list[tuple[Path, Path]] = []
    links: list[Path] = []

    for name in CONTENT_DIRS:
        src = claude / name
        if is_link(src):
            links.append(src)
        elif src.is_dir():
            for dirpath, dirnames, filenames in os.walk(src, followlinks=False):
                base = Path(dirpath)
                links += [base / d for d in dirnames if is_link(base / d)]
                dirnames[:] = sorted(d for d in dirnames if not is_link(base / d))
                for filename in sorted(filenames):
                    path = base / filename
                    if is_link(path):
                        links.append(path)
                    else:
                        moves.append((path, ai / path.relative_to(claude)))

    for name in CONTENT_FILES:
        src = claude / name
        if is_link(src):
            links.append(src)
        elif src.is_file():
            moves.append((src, ai / name))

    return moves, links


def classify_move(root: Path, src: Path, dst: Path) -> str:
    """'copy', 'identical', or the reason the original must be kept."""
    if link_on_path(root, dst):
        return "the destination is behind a link"
    if dst.is_file():
        return "identical" if dst.read_bytes() == src.read_bytes() else "the destination has other content"
    parent = dst.parent
    while parent != root and not parent.exists():
        parent = parent.parent
    if dst.exists() or not parent.is_dir():
        return "the destination is not a file"
    return "copy"


def remove_empty_dirs(directory: Path) -> bool:
    """Remove directory and its empty subdirectories. Links and files are never removed."""
    if is_link(directory) or not directory.is_dir():
        return False
    for child in list(directory.iterdir()):
        remove_empty_dirs(child)
    if any(directory.iterdir()):
        return False
    directory.rmdir()
    return True


def update_text(content: str) -> tuple[str, int]:
    """Replace .claude/ content paths with .ai/. Returns (new_content, change_count)."""
    new_content, count = CLAUDE_PATH_PATTERN.subn(".ai/", content)
    return new_content, count


def update_file(path: Path, dry_run: bool) -> int:
    """Update path references in a single file. Returns number of replacements made."""
    if path.suffix not in TEXT_EXTENSIONS:
        return 0
    try:
        content = path.read_text(encoding="utf-8")
    except (UnicodeDecodeError, PermissionError):
        return 0
    new_content, count = update_text(content)
    if count > 0 and not dry_run:
        path.write_text(new_content, encoding="utf-8")
    return count


def update_settings_json(settings_path: Path, dry_run: bool) -> list[str]:
    """Update plansDirectory and additionalDirectories in settings.json."""
    if not settings_path.exists():
        return []

    content = settings_path.read_text(encoding="utf-8")
    changes = []

    # plansDirectory
    new_content = re.sub(
        r'"plansDirectory"\s*:\s*"\./.claude/plans"',
        '"plansDirectory": "./.ai/plans"',
        content,
    )
    if new_content != content:
        changes.append('plansDirectory: "./.claude/plans" → "./.ai/plans"')
        content = new_content

    # additionalDirectories entries
    def replace_dir_entry(m):
        old = m.group(0)
        new = old.replace('"./.claude/', '"./.ai/').replace('"./\\.claude/', '"./.ai/')
        name = m.group(1)
        if name == ".claude":
            return old  # keep .claude itself so settings.json stays readable
        if '"./.claude/' in old:
            changes.append(f'  additionalDirectory: {old.strip()} → {new.strip()}')
            return new
        return old

    new_content = re.sub(r'"(\./\.claude[^"]*)"', replace_dir_entry, content)

    # Add .ai entries if not already present
    if '"./.ai"' not in new_content and '"additionalDirectories"' in new_content:
        new_content = new_content.replace(
            '"./.claude"',
            '"./.claude",\n      "./.ai"',
        )
        changes.append('Added "./.ai" to additionalDirectories')

    if new_content != settings_path.read_text(encoding="utf-8") and not dry_run:
        settings_path.write_text(new_content, encoding="utf-8")

    return changes


def main():
    parser = argparse.ArgumentParser(description="Migrate .claude/ content to .ai/")
    parser.add_argument("--apply", action="store_true", help="Apply changes (default is dry run)")
    parser.add_argument("--no-delete", action="store_true", help="Keep .claude/ content after migrating")
    parser.add_argument("--root", default=".", help="Repo root directory (default: auto-detect)")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")  # the output holds non-ASCII signs

    dry_run = not args.apply
    root = find_repo_root(Path(args.root))

    print(f"{'[DRY RUN] ' if dry_run else ''}Migrating: {root}")
    print()

    if not (root / ".claude").is_dir():
        print("ERROR: No .claude/ directory found.")
        sys.exit(1)

    if not needs_migration(root):
        print("Nothing to migrate — .claude/ already contains only settings files.")
        sys.exit(0)

    ai_dir = root / ".ai"

    # ── Step 1: Copy files ────────────────────────────────────────────────────
    # The comparison happens here, before step 2 rewrites paths inside .ai/.
    moves, links = collect_moves(root)
    removable: list[Path] = []  # originals whose content is in .ai/, byte for byte
    conflicts: list[tuple[Path, str]] = []
    print(f"Step 1: Copy {len(moves)} files from .claude/ to .ai/")
    for src, dst in moves:
        rel = src.relative_to(root / ".claude").as_posix()
        outcome = classify_move(root, src, dst)
        if outcome == "identical":
            print(f"  SAME: .ai/{rel}")
        elif outcome == "copy":
            print(f"  COPY: .claude/{rel} → .ai/{rel}")
            if not dry_run:
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(src, dst)
                if dst.read_bytes() != src.read_bytes():
                    outcome = "the copy could not be verified"
        if outcome in ("identical", "copy"):
            removable.append(src)
        else:
            print(f"  CONFLICT: .claude/{rel} is kept ({outcome})")
            conflicts.append((src, outcome))
    for link in links:
        print(f"  LINK: {link.relative_to(root).as_posix()} is left alone (never followed or deleted)")

    # Create gitkeep for empty dirs
    for name in CONTENT_DIRS:
        gitkeep = ai_dir / name / ".gitkeep"
        if not link_on_path(root, gitkeep) and not gitkeep.exists():
            print(f"  CREATE: .ai/{name}/.gitkeep")
            if not dry_run:
                (ai_dir / name).mkdir(parents=True, exist_ok=True)
                gitkeep.touch()

    print()

    # ── Step 2: Update references inside .ai/ files ───────────────────────────
    if not dry_run:
        total_replacements = 0
        updated_files = []
        for f in ai_dir.rglob("*"):
            if f.is_file() and not link_on_path(root, f):
                count = update_file(f, dry_run=False)
                if count:
                    updated_files.append((f.relative_to(root), count))
                    total_replacements += count
        print(f"Step 2: Updated {len(updated_files)} files inside .ai/ ({total_replacements} path replacements)")
        for path, count in updated_files:
            print(f"  {count:>3}x  {path}")
    else:
        # In dry run, estimate from copies
        estimate = sum(1 for src, _ in moves if src.suffix in TEXT_EXTENSIONS)
        print(f"Step 2: [DRY RUN] Would update path references in up to {estimate} .ai/ files")

    print()

    # ── Step 3: Update CLAUDE.md and AGENTS.md ─────────────────────────────────
    config_files = ["CLAUDE.md", "AGENTS.md"]
    step_3_changes = 0
    for fname in config_files:
        config_path = root / fname
        if config_path.exists():
            count = update_file(config_path, dry_run=dry_run)
            if count:
                print(f"Step 3: Updated {fname} ({count} path replacements){' [DRY RUN]' if dry_run else ''}")
                step_3_changes += count
            else:
                print(f"Step 3: {fname} — no .claude/ content paths found (already updated or not present)")
        else:
            print(f"Step 3: {fname} not found — skipping")
    print()

    # ── Step 4: Update settings.json ─────────────────────────────────────────
    settings_path = root / ".claude" / "settings.json"
    changes = update_settings_json(settings_path, dry_run=dry_run)
    if changes:
        print(f"Step 4: Updated .claude/settings.json{' [DRY RUN]' if dry_run else ''}:")
        for c in changes:
            print(f"  {c}")
    else:
        print("Step 4: settings.json — already up to date or not found")
    print()

    # ── Step 5: Update .github/copilot-instructions.md ───────────────────────
    copilot = root / ".github" / "copilot-instructions.md"
    if copilot.exists():
        count = update_file(copilot, dry_run=dry_run)
        if count:
            print(f"Step 5: Updated .github/copilot-instructions.md ({count} replacements){' [DRY RUN]' if dry_run else ''}")
        else:
            print("Step 5: .github/copilot-instructions.md — already up to date")
    else:
        print("Step 5: .github/copilot-instructions.md not found — skipping")
    print()

    # ── Step 6: Delete .claude/ content ──────────────────────────────────────
    if args.no_delete:
        print("Step 6: Skipping deletion (--no-delete)")
    else:
        # Only originals that are safe in .ai/ are deleted, one by one. A directory goes only when it is empty.
        for src in removable:
            if not dry_run:
                src.unlink()
        if not dry_run:
            for name in CONTENT_DIRS:
                remove_empty_dirs(root / ".claude" / name)
        if removable:
            print(f"Step 6: {'Would delete' if dry_run else 'Deleted'} from .claude/ ({len(removable)} files with a copy in .ai/):")
            for src in removable:
                print(f"  {src.relative_to(root).as_posix()}")
        else:
            print("Step 6: Nothing to delete from .claude/")

    print()

    # ── Summary ───────────────────────────────────────────────────────────────
    if dry_run:
        print("=" * 60)
        print("DRY RUN complete. No files were changed.")
        print("Run with --apply to execute the migration.")
    else:
        print("=" * 60)
        print("Migration complete.")
        print(f"  .claude/ now contains: {', '.join(p.name for p in (root / '.claude').iterdir())}")
        print(f"  .ai/ directories:      {', '.join(sorted(p.name for p in ai_dir.iterdir() if p.is_dir()))}")

    if conflicts:
        print()
        print(f"{len(conflicts)} CONFLICT(S): these originals are not in .ai/ and are kept. Merge them by hand:")
        for src, reason in conflicts:
            print(f"  {src.relative_to(root).as_posix()} ({reason})")
        sys.exit(1)


if __name__ == "__main__":
    main()
