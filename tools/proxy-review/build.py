"""Build a self-contained local proxy review page from a local catalog JSON."""
import argparse
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    data = json.loads(args.data.read_text(encoding="utf-8"))
    models = data.get("models")
    if not isinstance(models, list) or not models:
        parser.error("catalog must contain a nonempty models array")
    ids = [model["id"] for model in models]
    if len(ids) != len(set(ids)):
        parser.error("catalog contains duplicate object IDs")
    source = Path(__file__).resolve().parent
    shell = (source / "shell.html").read_text(encoding="utf-8")
    payload = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")
    page = shell.replace("__PROXY_DATA__", payload)
    page = page.replace("__PROXY_RENDERER__", (source / "renderer.js").read_text(encoding="utf-8"))
    page = page.replace("__PROXY_APP__", (source / "views.js").read_text(encoding="utf-8") +
                        (source / "app.js").read_text(encoding="utf-8"))
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(page, encoding="utf-8")
    print(f"Built {args.output} with {len(models)} entries")


if __name__ == "__main__":
    main()
