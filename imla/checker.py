"""Talks to the .NET checker (checker/Imla.Checker) over JSON lines on stdin and stdout."""
from __future__ import annotations

import json
import os
import shlex
import subprocess
import threading
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_DATA = ROOT / "engine" / "data"


class CheckerError(RuntimeError):
    pass


def default_command() -> list[str]:
    """The published binary if there is one, else the checker project through the .NET SDK."""
    data = os.environ.get("IMLA_DATA_DIR", str(DEFAULT_DATA))
    published = ROOT / "bin" / "imla-checker"
    if published.exists():
        return [str(published), "--data", data]
    project = ROOT / "checker" / "Imla.Checker"
    if project.exists():
        return ["dotnet", "run", "--project", str(project), "-c", "Release", "--", "--data", data]
    raise CheckerError("no checker here: set IMLA_CHECKER_CMD to the command that starts imla-checker")


class Checker:
    """One long-running checker process; check() is safe to call from several threads."""

    def __init__(self, command: list[str] | str | None = None):
        if isinstance(command, str):
            command = shlex.split(command)
        self.command = command or default_command()
        self._process: subprocess.Popen | None = None
        self._lock = threading.Lock()
        self._next = 0
        # The dictionary the checker loaded: "wikiferheng", or "mezopotamya" with IMLA_WEQF_DIR set.
        self.source: str | None = None

    def start(self) -> None:
        if self._process and self._process.poll() is None:
            return
        self._process = subprocess.Popen(
            self.command, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=None,
            text=True, encoding="utf-8", bufsize=1,
        )
        answer = self._send({"ping": True})
        if not answer.get("ready"):
            raise CheckerError("checker did not start")
        self.source = answer.get("source")

    def close(self) -> None:
        if self._process:
            self._process.stdin.close()
            self._process.wait(timeout=10)
            self._process = None

    def __enter__(self) -> "Checker":
        self.start()
        return self

    def __exit__(self, *exc) -> None:
        self.close()

    def check(self, text: str) -> list[dict]:
        """Findings for a text (masked wikitext); offsets index that text."""
        self.start()
        with self._lock:
            self._next += 1
            answer = self._send({"id": str(self._next), "text": text})
        if "error" in answer:
            raise CheckerError(answer["error"])
        return answer.get("findings", [])

    def _send(self, request: dict) -> dict:
        assert self._process and self._process.stdin and self._process.stdout
        # One request per line: the text's own newlines are escaped by JSON.
        try:
            self._process.stdin.write(json.dumps(request, ensure_ascii=False) + "\n")
            self._process.stdin.flush()
        except BrokenPipeError:
            line = ""
        else:
            line = self._process.stdout.readline()
        if not line:
            # The checker writes its reason to stderr, which goes to the job's log.
            raise CheckerError(f"checker stopped with exit code {self._process.wait(timeout=10)}")
        return json.loads(line)
