"""Reads pages from and saves edits to the wiki through the Action API."""
from __future__ import annotations

from dataclasses import dataclass
from typing import Iterator

import requests
from requests_oauthlib import OAuth1


@dataclass
class Page:
    page_id: int
    title: str
    revid: int
    timestamp: str
    text: str


class EditConflict(Exception):
    """The page changed between reading and saving."""


class ApiError(Exception):
    def __init__(self, code: str, info: str = ""):
        super().__init__(f"{code}: {info}")
        self.code = code


class Wiki:
    def __init__(self, api_url: str, user_agent: str, auth: OAuth1 | None = None):
        self.api_url = api_url
        self.session = requests.Session()
        self.session.headers["User-Agent"] = user_agent
        self.auth = auth

    def _call(self, method: str, **params) -> dict:
        params.update(format="json", formatversion="2")
        if method == "GET":
            response = self.session.get(self.api_url, params=params, auth=self.auth, timeout=60)
        else:
            response = self.session.post(self.api_url, data=params, auth=self.auth, timeout=60)
        response.raise_for_status()
        data = response.json()
        if "error" in data:
            raise ApiError(data["error"].get("code", "unknown"), data["error"].get("info", ""))
        return data

    def get(self, **params) -> dict:
        return self._call("GET", **params)

    def post(self, **params) -> dict:
        return self._call("POST", **params)

    def pages(self, titles: list[str] | None = None, pageids: list[int] | None = None) -> list[Page]:
        """Current wikitext of up to 50 pages; missing pages and redirects are left out."""
        params = dict(action="query", prop="revisions", rvprop="ids|timestamp|content", rvslots="main")
        if titles:
            params["titles"] = "|".join(titles)
        if pageids:
            params["pageids"] = "|".join(str(p) for p in pageids)
        data = self.get(**params)
        result = []
        for page in data.get("query", {}).get("pages", []):
            if page.get("missing") or page.get("invalid") or "revisions" not in page or page.get("ns") != 0:
                continue
            rev = page["revisions"][0]
            text = rev["slots"]["main"].get("content", "")
            if text.lstrip().upper().startswith("#"):  # redirect
                continue
            result.append(Page(page["pageid"], page["title"], rev["revid"], rev["timestamp"], text))
        return result

    def page(self, page_id: int) -> Page | None:
        found = self.pages(pageids=[page_id])
        return found[0] if found else None

    def random_titles(self, count: int) -> Iterator[str]:
        while count > 0:
            batch = min(count, 500)
            data = self.get(action="query", list="random", rnnamespace=0, rnfilterredir="nonredirects", rnlimit=batch)
            for item in data["query"]["random"]:
                yield item["title"]
            count -= batch

    def all_titles(self, start: str = "", limit: int = 0) -> Iterator[str]:
        params = dict(action="query", list="allpages", apnamespace=0, apfilterredir="nonredirects", aplimit=500)
        if start:
            params["apfrom"] = start
        seen = 0
        while True:
            data = self.get(**params)
            for item in data["query"]["allpages"]:
                yield item["title"]
                seen += 1
                if limit and seen >= limit:
                    return
            if "continue" not in data:
                return
            params.update(data["continue"])

    def username(self) -> str:
        return self.get(action="query", meta="userinfo")["query"]["userinfo"]["name"]

    def edit(self, page: Page, text: str, summary: str, tags: str = "") -> int:
        """Saves the text over the revision that was read; returns the new revision id."""
        token = self.get(action="query", meta="tokens", type="csrf")["query"]["tokens"]["csrftoken"]
        params = dict(
            action="edit", pageid=page.page_id, text=text, summary=summary, baserevid=page.revid,
            basetimestamp=page.timestamp, nocreate=1, token=token,
        )
        params["assert"] = "user"
        if tags:
            params["tags"] = tags
        try:
            data = self.post(**params)
        except ApiError as error:
            if error.code in ("editconflict", "pagedeleted"):
                raise EditConflict(error.code) from error
            raise
        edit = data.get("edit", {})
        if edit.get("result") != "Success":
            raise ApiError("edit-failed", str(edit))
        return edit.get("newrevid") or page.revid
