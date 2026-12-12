"""Command-line jobs: flask --app imla scan ..., flask --app imla stats."""
from __future__ import annotations

import json
import logging

import click
from flask import Flask, current_app

from . import scan as scanning
from . import store
from .checker import Checker
from .mediawiki import Wiki

log = logging.getLogger(__name__)


def register(app: Flask) -> None:
    @app.cli.command("scan")
    @click.option("--titles", help="Page titles separated by |.")
    @click.option("--random", "random_count", type=int, default=0, help="Scan this many random articles.")
    @click.option("--all", "all_pages", is_flag=True, help="Scan all articles (with --limit and --from).")
    @click.option("--from", "start", default="", help="With --all: first title.")
    @click.option("--dump", type=click.Path(exists=True), help="A pages-articles XML dump (.xml or .xml.bz2).")
    @click.option("--limit", type=int, default=0, help="Stop after this many pages (0: no limit).")
    @click.option("--checker", "checker_cmd", default=None, help="Command that starts imla-checker.")
    def scan_command(titles, random_count, all_pages, start, dump, limit, checker_cmd):
        """Scans articles and stores the spelling findings."""
        cfg = current_app.config
        wiki = Wiki(cfg["WIKI_API"], cfg["USER_AGENT"])
        if dump:
            pages = scanning.dump_pages(dump, limit)
        elif titles:
            pages = scanning.fetch(wiki, titles.split("|"))
        elif random_count:
            pages = scanning.fetch(wiki, wiki.random_titles(random_count))
        elif all_pages:
            pages = scanning.fetch(wiki, wiki.all_titles(start, limit))
        else:
            raise click.UsageError("give --titles, --random, --all or --dump")
        with Checker(checker_cmd or cfg["CHECKER_CMD"] or None) as checker:
            counts = scanning.scan_pages(pages, checker, store())
            counts["source"] = checker.source
        click.echo(json.dumps(counts))

    @app.cli.command("stats")
    def stats_command():
        """Counts of pages, findings by status and decisions by outcome."""
        click.echo(json.dumps(store().stats(), indent=2))
