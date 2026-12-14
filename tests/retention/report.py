"""Type-only retaining paths for this offline test process, with automatic local graph cleanup."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import subprocess


def main() -> None:
    with TemporaryDirectory(prefix='chatlet-ui-types-') as work:
        tools = Path(work) / 'tools'
        graph = Path(work) / 'controls.gcdump'
        subprocess.run(['dotnet', 'tool', 'install', 'dotnet-gcdump', '--version', '10.0.750501',
                        '--tool-path', tools, '--configfile', 'NuGet.Config'], check=True, timeout=75)
        compiler, = tools.rglob('dotnet-gcdump.dll')
        # The running fixture launches this script as its own direct child. There is no PID input.
        subprocess.run(['dotnet', '--roll-forward', 'Major', compiler, 'collect', '-p', str(os.getppid()),
                        '-o', graph, '--timeout', '35'], check=True, timeout=50)
        project = Path(__file__).with_name('Retention.csproj')
        subprocess.run(['dotnet', 'run', '--project', project, f'-p:GraphTool={compiler.parent}',
                        '--', graph], check=True, timeout=60)


if __name__ == '__main__':
    main()
