"""Stage only the files needed to install FileTree on dolente.se."""

from argparse import ArgumentParser
from difflib import unified_diff
from pathlib import Path
from shutil import copyfile
from urllib.request import urlopen


def integrate(page):
    target = 'href="/filetree/"'
    if target in page:
        if page.count(target) != 1:
            raise ValueError("Check existing FileTree links before updating the index")
        return page
    start = page.index('<nav class="chapters"')
    end = page.index("</nav>", start)
    if 'href="/ytsaver/"' not in page[start:end]:
        raise ValueError("Dolente navigation changed. Review the current index before uploading.")
    anchor = page.rindex("</a>", start, end) + len("</a>")
    row = ('\n      <a href="/filetree/"><small>IV</small><span><b>FileTree</b>'
           '<span class="desc">Explore disk usage on Windows and Linux</span></span>'
           '<i aria-hidden="true">→</i></a>')
    page = page[:anchor] + row + page[anchor:]
    page = page.replace("Sheet Music &amp; YTSaver", "Sheet Music, YTSaver &amp; FileTree")
    return page.replace(
        "Solve technical puzzles, browse free classical piano scores or save YouTube videos with YTSaver.",
        "Solve puzzles, browse classical piano scores, save videos with YTSaver or explore disk usage with FileTree."
    )


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--home", type=Path, help="Local copy of the current Dolente landing page")
    parser.add_argument("--output", type=Path, default=Path("artifacts/site"))
    args = parser.parse_args()
    if args.home:
        original = args.home.read_text(encoding="utf-8")
    else:
        with urlopen("https://dolente.se/", timeout=25) as response:
            original = response.read().decode("utf-8")
    updated = integrate(original)
    assert integrate(updated) == updated
    for link in ("/puzzle/", "/music/", "/ytsaver/", "/filetree/"):
        assert f'href="{link}"' in updated
    source = Path(__file__).parent / "filetree"
    dest = args.output / "filetree"
    dest.mkdir(parents=True, exist_ok=True)
    for name in ("index.html", "overview.png", "folder.png"):
        copyfile(source / name, dest / name)
    product = (dest / "index.html").read_text(encoding="utf-8")
    for value in ("overview.png", "folder.png", "win-x64.zip", "linux-x64.tar.gz", "nocturne.css"):
        assert value in product
    (args.output / "index.html").write_text(updated, encoding="utf-8", newline="")
    print("".join(unified_diff(original.splitlines(True), updated.splitlines(True),
                               "dolente.se/index.html", "site/index.html", n=26)))


if __name__ == "__main__":
    main()
