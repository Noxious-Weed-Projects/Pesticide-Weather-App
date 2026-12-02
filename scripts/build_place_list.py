"""Builds the place list bundled with the app from the U.S. Census Bureau Gazetteer "Places" file.

Usage:
    python scripts/build_place_list.py <path to YYYY_Gaz_place_national.zip>

Download the zip from https://www.census.gov/geographies/reference-files/time-series/geo/gazetteer-files.html
(Places, national file). The output replaces src/PesticideWeatherApp.App/Resources/Raw/us-places.txt.

Each output line is: name|state|latitude|longitude
"""

import io
import pathlib
import sys
import zipfile

OUTPUT = pathlib.Path(__file__).resolve().parent.parent / "src" / "PesticideWeatherApp.App" / "Resources" / "Raw" / "us-places.txt"


# Places the Census Bureau lists under a name nobody searches for: mostly cities that
# merged with their county and carry both names.
RENAMED = {
    ("Urban Honolulu", "HI"): "Honolulu",
    ("Athens-Clarke County", "GA"): "Athens",
    ("Augusta-Richmond County", "GA"): "Augusta",
    ("Macon-Bibb County", "GA"): "Macon",
    ("Lexington-Fayette", "KY"): "Lexington",
    ("Nashville-Davidson", "TN"): "Nashville",
    ("Hartsville/Trousdale County", "TN"): "Hartsville",
    ("Anaconda-Deer Lodge County", "MT"): "Anaconda",
    ("Butte-Silver Bow", "MT"): "Butte",
}


def clean_name(name: str) -> str:
    """Drops the Census legal description ("city", "CDP", "town", ...) from the end of a place name.

    The description is always lower case or "CDP"; the name itself ends in a capitalised word.
    """
    name = name.replace(" (balance)", "").strip()
    words = name.split(" ")
    while len(words) > 1 and (words[-1] == "CDP" or (words[-1].isalpha() and words[-1].islower())):
        words.pop()
    return " ".join(words)


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2

    source = pathlib.Path(sys.argv[1])
    with zipfile.ZipFile(source) as archive:
        member = archive.namelist()[0]
        text = archive.read(member).decode("utf-8")

    lines = text.splitlines()
    header = [column.strip() for column in lines[0].split("|")]
    index = {column: position for position, column in enumerate(header)}

    seen = set()
    rows = []
    for line in lines[1:]:
        if not line.strip():
            continue
        columns = [column.strip() for column in line.split("|")]
        state = columns[index["USPS"]]
        name = clean_name(columns[index["NAME"]])
        name = RENAMED.get((name, state), name)
        latitude = float(columns[index["INTPTLAT"]])
        longitude = float(columns[index["INTPTLONG"]])
        if not name or "|" in name or len(state) != 2:
            raise ValueError(f"Unexpected row: {line!r}")

        # The same place can be listed twice (for example as a city and as its balance).
        key = (name, state, round(latitude, 2), round(longitude, 2))
        if key in seen:
            continue
        seen.add(key)
        rows.append(f"{name}|{state}|{latitude:.4f}|{longitude:.4f}")

    year = member.split("_")[0]
    out = io.StringIO()
    out.write(f"# U.S. Census Bureau, {year} Gazetteer Files, Places. Public domain. Built by scripts/build_place_list.py.\n")
    out.write("# name|state|latitude|longitude\n")
    out.write("\n".join(rows))
    out.write("\n")

    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_text(out.getvalue(), encoding="utf-8", newline="\n")
    print(f"Wrote {len(rows)} places to {OUTPUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
