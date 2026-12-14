"""Encode a successful walkthrough recording in private scratch space before replacing the example."""
from __future__ import annotations

import argparse
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--english', action='store_true')
    args = parser.parse_args()
    target = Path('docs/examples') / ('walkthrough.mp4' if args.english else 'walkthrough.zh-Hans.mp4')
    raw = Path('proof-out/walkthrough.bgra')
    length = raw.stat().st_size
    if not length or length % (1280 * 720 * 4):
        raise ValueError('Empty or truncated recording')
    target.parent.mkdir(exist_ok=True, parents=True)
    # AVAssetWriter can retain a private sidecar while it optimizes the output for streaming.
    with TemporaryDirectory(dir=raw.parent) as tmp:
        video = Path(tmp) / 'video.mp4'
        if sys.platform == 'darwin':
            command = ['swift', 'build/encode-preview.swift', raw, video]
        else:
            command = ['ffmpeg', '-nostdin', '-loglevel', 'error', '-f', 'rawvideo', '-pixel_format', 'bgra',
                       '-video_size', '1280x720', '-framerate', '30', '-i', raw, '-c:v', 'libx264', '-crf', '16',
                       '-pix_fmt', 'yuv420p', '-movflags', '+faststart', video]
        subprocess.run(command, check=True, timeout=300)
        if video.stat().st_size < 4096 or video.read_bytes()[4:8] != b'ftyp':
            raise ValueError('No MPEG-4 output')
        video.replace(target)
        raw.unlink()
    print(f'{target} · {length // (1280 * 720 * 4)} frames')


if __name__ == '__main__':
    main()
