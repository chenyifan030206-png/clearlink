"""LAB receiver. Local picker owns the directory and basename, never the peer.
Requires a private, trusted directory on a filesystem supporting hard links.
"""
import hashlib
import os
import shutil
import tempfile
from pathlib import Path


def receive(destination: Path, size, digest, chunks, permitted, ready):
    if not permitted() or not 0 < size <= 32 * 1024**2:
        raise PermissionError
    if shutil.disk_usage(destination.parent).free < size + 1024**2:
        raise OSError("insufficient space")
    sha = hashlib.sha256()
    with tempfile.NamedTemporaryFile(dir=destination.parent, delete=False) as out:
        temp = Path(out.name)
        try:
            for block in chunks:
                if not permitted() or not ready():
                    raise PermissionError
                if not 0 < len(block) <= min(12000, size):
                    raise ValueError
                sha.update(block)
                out.write(block)
                size -= len(block)
            if size or sha.digest() != digest:
                raise ValueError
            out.flush()
            os.fsync(out.fileno())
            out.close()
            if not permitted() or not ready():
                raise PermissionError
            os.link(temp, destination)
        finally:
            out.close()
            temp.unlink(missing_ok=True)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as root:
        target = Path(root) / "sample.bin"
        chunks = [bytes(12000), b"test"]
        data = b"".join(chunks)
        digest = hashlib.sha256(data).digest()
        for case, expected in [
            ("deny", PermissionError), ("revoke", PermissionError),
            ("before_commit", PermissionError), ("busy", PermissionError),
            ("quota", PermissionError), ("digest", ValueError),
            ("truncated", ValueError), ("oversize", ValueError),
            ("allow", None), ("overwrite", FileExistsError)
        ]:
            grants = iter([case != "deny", True, case != "revoke", case != "before_commit"])
            try:
                receive(target, 2**30 if case == "quota" else len(data),
                        b"" if case == "digest" else digest,
                        chunks[:1] if case == "truncated" else [data] if case == "oversize" else chunks,
                        lambda: next(grants), lambda: case != "busy")
            except Exception as exc:
                if type(exc) is not expected:
                    raise
            else:
                assert expected is None
            assert list(Path(root).iterdir()) == ([target] if case in ("allow", "overwrite") else [])
            if target.exists():
                assert target.read_bytes() == data
            print("PASS local file", case)
