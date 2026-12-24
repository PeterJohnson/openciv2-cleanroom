"""Native Apple silicon checks for the pinned standalone media tools."""
import subprocess


def libraries(path):
    arch = subprocess.check_output(['lipo', '-archs', str(path)], text=True).strip()
    if arch != 'arm64':
        raise ValueError('Expected an arm64 media tool')
    dynamic = subprocess.check_output(['otool', '-L', str(path)], text=True)
    linked = [line.strip().split(' (')[0] for line in dynamic.splitlines()[1:] if line.strip()]
    allowed = {'/System/Library/Frameworks/' + name + '.framework/Versions/A/' + name
               for name in ('CoreFoundation', 'CoreVideo', 'CoreMedia')}
    if '/usr/lib/libSystem.B.dylib' not in linked or set(linked) - allowed - {'/usr/lib/libSystem.B.dylib'}:
        raise ValueError('Unexpected external video library: ' + repr(linked))
    return linked
