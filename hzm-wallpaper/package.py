# Packages the native app, the Lively wallpaper archive and preview images.
# Run from the workspace root:  <bundled python> hzm-wallpaper/package.py
from __future__ import annotations

import json
import shutil
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
WORK = ROOT.parent
OUT = WORK / "output"
DIST = ROOT / "dist"
ASSETS = ROOT / "assets"


def copy_tree(src: Path, dst: Path) -> None:
    if dst.exists():
        shutil.rmtree(dst)
    shutil.copytree(src, dst)


def zip_dir(src: Path, zip_path: Path) -> None:
    if zip_path.exists():
        zip_path.unlink()
    with zipfile.ZipFile(
        zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9, allowZip64=True
    ) as zf:
        for path in sorted(src.rglob("*")):
            if path.is_file():
                zf.write(path, path.relative_to(src).as_posix())


def main() -> None:
    OUT.mkdir(exist_ok=True)

    # Never ship test saves, logs or debug binaries.
    for junk in ("data", "startup.log", "debug.port", "debug.stay", "HZMDongDebug.exe"):
        target = DIST / junk
        if target.is_dir():
            shutil.rmtree(target)
        elif target.exists():
            target.unlink()

    app_dir = OUT / "一颗小冻-桌面壁纸"
    copy_tree(DIST, app_dir)
    shutil.copy2(ROOT / "使用说明.txt", app_dir / "使用说明.txt")
    shutil.copy2(ASSETS / "preview.png", app_dir / "预览图.png")
    shutil.copy2(ROOT / "THIRD-PARTY-NOTICES.txt", app_dir / "第三方许可声明.txt")
    zip_dir(app_dir, OUT / "一颗小冻-桌面壁纸-Windows-x64.zip")

    # Lively Wallpaper archive: LivelyInfo.json and index.html at archive root.
    lively_dir = OUT / "一颗小冻-Lively壁纸"
    if lively_dir.exists():
        shutil.rmtree(lively_dir)
    lively_dir.mkdir()
    shutil.copy2(ROOT / "web" / "index.html", lively_dir / "index.html")
    shutil.copy2(ASSETS / "preview.jpg", lively_dir / "preview.jpg")
    shutil.copy2(ROOT / "lively_README.txt", lively_dir / "README.txt")
    lively_info = {
        "AppVersion": "2.2.1.0",
        "Title": "一颗小冻",
        "Thumbnail": "preview.jpg",
        "Preview": None,
        "Desc": "一颗小冻 2.12.7 · 完整保留原网页互动的离线像素房间壁纸。",
        "Author": "原网页：k84t5rfb6r-ux（本地封装）",
        "License": "",
        "Contact": "",
        "Type": 1,
        "FileName": "index.html",
        "Arguments": "--audio",
        "IsAbsolutePath": False,
        "Id": None,
        "Tags": ["一颗小冻", "像素", "养成", "互动", "桌宠"],
        "Version": 1,
    }
    (lively_dir / "LivelyInfo.json").write_text(
        json.dumps(lively_info, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    # Lively only treats ".zip" as an importable wallpaper package (newer
    # builds may additionally know ".lively"; older ones do not). Always ship
    # the ZIP, and remove any old .lively file so it cannot be picked by mistake.
    old_lively = OUT / "一颗小冻-Lively壁纸.lively"
    if old_lively.exists():
        old_lively.unlink()
    zip_dir(lively_dir, OUT / "一颗小冻-Lively壁纸.zip")

    shutil.copy2(ASSETS / "preview.png", OUT / "一颗小冻-预览图.png")
    print("Packaged:")
    for path in sorted(OUT.glob("一颗小冻*")):
        print(" ", path.name, path.stat().st_size)


if __name__ == "__main__":
    main()
