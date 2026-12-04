"""Copy an explicitly exported Aseprite sheet and its tags into this CP pack.

Run while the game is closed. Does not regenerate the art, music or scene.
"""
import argparse
import json
import math
from pathlib import Path
import struct


def export(sheet: Path, data: Path, pack: Path):
    image = sheet.read_bytes()
    if image[:8] != b'\x89PNG\r\n\x1a\n' or image[12:16] != b'IHDR':
        raise ValueError('Export a PNG sprite sheet.')
    width, height = struct.unpack('>II', image[16:24])
    supplied = json.loads(data.read_text(encoding='utf-8-sig'))
    records = supplied['frames']
    records = list(records.values()) if isinstance(records, dict) else records
    frames = []
    for record in records:
        r = record['frame']
        if record.get('trimmed') or record.get('rotated') or r['w'] != 32 or r['h'] != 32:
            raise ValueError('Keep full 32x32 frames, with trimming/rotation disabled.')
        if r['x'] < 0 or r['y'] < 0 or r['x'] + 32 > width or r['y'] + 32 > height or record['duration'] <= 0:
            raise ValueError('A frame lies outside the exported PNG or has no duration.')
        frames.append(dict(X=r['x'], Y=r['y'], Width=32, Height=32, Duration=record['duration']))
    tags = {tag['name']: tag for tag in supplied['meta']['frameTags']}
    idle, turn, sing, settle = (tags[key] for key in ('Idle', 'Turn', 'Sing', 'Return'))
    if not (idle['from'] == 0 <= idle['to'] < turn['from'] <= turn['to']
            and turn['to'] + 1 == sing['from'] <= sing['to']
            and sing['to'] + 1 == settle['from'] <= settle['to'] < len(frames)):
        raise ValueError('Keep ordered Idle, Turn, Sing and Return tags; Turn/Sing/Return must be contiguous.')
    target = pack / 'assets/animation.json'
    animation = json.loads(target.read_text(encoding='utf-8-sig'))
    for key in ('SongDurationMs', 'PrankSongDurationMs'):
        if not isinstance(animation[key], (int, float)) or not math.isfinite(animation[key]) or animation[key] <= 0:
            raise ValueError('Keep the actual positive recording durations in assets/animation.json.')
    animation.update(Frames=frames, StartFrame=turn['from'], SingFrom=sing['from'],
                     SingThrough=sing['to'], EndFrame=settle['to'])
    # Validation finishes before either actual derivative changes. The master
    # and all recordings remain alone. Export while the game is closed.
    (pack / 'assets/Herring.png').write_bytes(image)
    target.write_text(json.dumps(animation, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    return {'frames': len(frames), 'texture': str(pack / 'assets/Herring.png'), 'timeline': str(target)}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sheet', type=Path, required=True)
    parser.add_argument('--data', type=Path, required=True)
    parser.add_argument('--pack-dir', type=Path, default=Path(__file__).resolve().parents[1])
    args = parser.parse_args()
    print(json.dumps(export(args.sheet.resolve(strict=True), args.data.resolve(strict=True), args.pack_dir.resolve(strict=True)), indent=2))
