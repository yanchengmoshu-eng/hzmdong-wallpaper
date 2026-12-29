# Builds the all-in-one share archive from the already-built native app and Lively zip.
# Run after build.ps1 and package.py:
#   <bundled python> hzm-wallpaper/make_share_pack.py
from __future__ import annotations

import shutil
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
WORK = ROOT.parent
OUT = WORK / "output"
SHARE_NAME = "一颗小冻-互动壁纸-分享包"
STAGE = OUT / SHARE_NAME

NATIVE_RUNTIME_FILES = [
    "HZMDongWallpaper.exe",
    "HZMDongWallpaper.exe.config",
    "Microsoft.Web.WebView2.Core.dll",
    "Microsoft.Web.WebView2.WinForms.dll",
    "WebView2Loader.dll",
    "app.ico",
]


def write_doc(src: Path, dst: Path) -> None:
    """Copy a UTF-8 text document as Windows-friendly UTF-8 BOM + CRLF."""
    text = src.read_text(encoding="utf-8-sig").replace("\r\n", "\n").replace("\r", "\n")
    dst.parent.mkdir(parents=True, exist_ok=True)
    with open(dst, "w", encoding="utf-8-sig", newline="") as f:
        f.write(text.replace("\n", "\r\n"))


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
    native = OUT / "一颗小冻-桌面壁纸"
    lively_zip = OUT / "一颗小冻-Lively壁纸.zip"
    if not (native / "HZMDongWallpaper.exe").is_file():
        raise SystemExit("Native build missing; run build.ps1 and package.py first.")
    if not lively_zip.is_file():
        raise SystemExit("Lively zip missing; run package.py first.")

    if STAGE.exists():
        shutil.rmtree(STAGE)
    STAGE.mkdir(parents=True)

    # 00: overview + comparison + quick start for both versions
    write_doc(ROOT / "先看这里-两版本总说明.txt", STAGE / "00-先看这里-总说明.txt")
    shutil.copy2(ROOT / "THIRD-PARTY-NOTICES.txt", STAGE / "第三方许可声明.txt")
    shutil.copy2(ROOT / "assets" / "preview.png", STAGE / "预览图.png")

    # 01: native interactive version, ready to run after extraction
    n_dir = STAGE / "01-原生互动版"
    n_dir.mkdir()
    for name in NATIVE_RUNTIME_FILES:
        shutil.copy2(native / name, n_dir / name)
    shutil.copytree(native / "web", n_dir / "web")
    write_doc(ROOT / "使用说明.txt", n_dir / "原生版-使用说明.txt")
    shutil.copy2(ROOT / "THIRD-PARTY-NOTICES.txt", n_dir / "第三方许可声明.txt")

    # 02: Lively wallpaper package; the inner zip must be imported as-is
    l_dir = STAGE / "02-Lively壁纸包"
    l_dir.mkdir()
    shutil.copy2(lively_zip, l_dir / lively_zip.name)
    write_doc(ROOT / "lively_README.txt", l_dir / "Lively版-使用说明.txt")

    share_zip = OUT / f"{SHARE_NAME}.zip"
    zip_dir(STAGE, share_zip)

    # A standalone copy of the summary for quick reading/sharing.
    write_doc(ROOT / "先看这里-两版本总说明.txt", OUT / "一颗小冻-两版本总说明.txt")

    print("Built share pack:")
    print(" ", share_zip.name, share_zip.stat().st_size, "bytes")
    for path in sorted(STAGE.rglob("*")):
        if path.is_file():
            print("    ", path.relative_to(STAGE).as_posix(), path.stat().st_size)


if __name__ == "__main__":
    main()
