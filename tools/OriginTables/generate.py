#!/usr/bin/env python3
"""Builds the Origin HeartGold tables that the engine embeds, from the patched ROM.

Usage: python3 -I tools/OriginTables/generate.py <Origin HeartGold .nds>
Writes src/PKForge.Engine/OriginHeartGold/Data/*.json.

The ROM must be the one whose SHA-1 is PINNED_SHA1 (Origin HeartGold v4.0.3 with the
English patch 1.0.0-rc8). Any other file is refused, so a table can never drift from the
version its README cites. Output is deterministic: re-running it is a no-op diff.

Read from the ROM:
  a/0/0/2         personal data, 52-byte records: base stats at 0-5 (HP, Atk, Def, Spe,
                  SpA, SpD), growth rate at 0x13. Records 1-1025 are the national species,
                  1026-1440 their forms.
  ARM9 0x020FEDC0 the form table: FORM_COUNT entries of {u16 species, u16 personal record,
                  u8 form, pad}. The ARM9 is stored uncompressed at file offset 0x4000.
"""
import hashlib
import json
import struct
import sys
from pathlib import Path

PINNED_SHA1 = "a54a647599d59ed0060dfc4375c289d6e041318a"
GAME_CODE = "IPKJ"

REPO = Path(__file__).resolve().parents[2]
OUTPUT = REPO / "src/PKForge.Engine/OriginHeartGold/Data"

NATIONAL_LAST = 1025
RECORD_SIZE = 52
FORMS_OFFSET = 0x4000 + 0xFEDC0
FORM_COUNT = 0x19F


def fail(message):
    sys.exit(f"generate.py: {message}")


# ── NDS file system ──

class Rom:
    def __init__(self, data):
        self.data = data
        fnt_offset, fnt_size, fat_offset, fat_size = struct.unpack_from("<IIII", data, 0x40)
        self.fnt = data[fnt_offset:fnt_offset + fnt_size]
        fat = data[fat_offset:fat_offset + fat_size]
        self.fat = [struct.unpack_from("<II", fat, i * 8) for i in range(fat_size // 8)]
        self.paths = {}
        self._walk(0xF000, "")

    def _walk(self, directory, prefix):
        offset, file_id, _ = struct.unpack_from("<IHH", self.fnt, (directory & 0xFFF) * 8)
        while (length := self.fnt[offset]) != 0:
            offset += 1
            name = self.fnt[offset:offset + (length & 0x7F)].decode("ascii")
            offset += length & 0x7F
            if length & 0x80:
                self._walk(struct.unpack_from("<H", self.fnt, offset)[0], f"{prefix}{name}/")
                offset += 2
            else:
                self.paths[prefix + name] = file_id
                file_id += 1

    def narc(self, path):
        start, end = self.fat[self.paths[path]]
        data = self.data[start:end]
        if data[:4] != b"NARC":
            fail(f"{path} is not a NARC")
        offset = struct.unpack_from("<H", data, 0xC)[0]
        entries, image = [], None
        for _ in range(3):
            magic, size = data[offset:offset + 4], struct.unpack_from("<I", data, offset + 4)[0]
            if magic == b"BTAF":
                count = struct.unpack_from("<H", data, offset + 8)[0]
                entries = [struct.unpack_from("<II", data, offset + 12 + i * 8) for i in range(count)]
            elif magic == b"GMIF":
                image = offset + 8
            offset += size
        return [data[image + a:image + b] for a, b in entries]


def personal(record):
    hp, attack, defense, speed, sp_attack, sp_defense = record[0:6]
    return {"base": [hp, attack, defense, sp_attack, sp_defense, speed], "growth": record[0x13]}


def write_json(name, table):
    lines = [f"{json.dumps(str(k))}:{json.dumps(v, separators=(',', ':'))}" for k, v in table]
    (OUTPUT / name).write_text("{\n" + ",\n".join(lines) + "\n}\n", encoding="utf-8")


def main():
    if len(sys.argv) != 2:
        fail("usage: generate.py <Origin HeartGold .nds>")
    data = Path(sys.argv[1]).read_bytes()
    if hashlib.sha1(data).hexdigest() != PINNED_SHA1 or data[12:16] != GAME_CODE.encode():
        fail(f"not Origin HeartGold v4.0.3, English patch rc8 (SHA-1 {PINNED_SHA1})")
    records = Rom(data).narc("a/0/0/2")
    if any(len(r) != RECORD_SIZE for r in records):
        fail("a/0/0/2 does not hold 52-byte personal records")

    # Every record is kept, forms included: a form's stats are its own record's.
    species = [(i, personal(records[i])) for i in range(1, len(records))]

    forms = []
    for i in range(FORM_COUNT):
        base, record, form = struct.unpack_from("<HHB", data, FORMS_OFFSET + i * 6)
        if base == 0 or record == 0:
            continue
        if not (1 <= base <= NATIONAL_LAST) or not (NATIONAL_LAST < record < len(records)):
            fail(f"form entry {i} ({base}, {record}, {form}) is out of range: is FORMS_OFFSET right?")
        forms.append((f"{base}-{form}", record))
    forms.sort(key=lambda kv: tuple(int(p) for p in kv[0].split("-")))

    OUTPUT.mkdir(parents=True, exist_ok=True)
    write_json("species.json", species)
    write_json("forms.json", forms)
    print(f"species.json: {len(species)} records; forms.json: {len(forms)} forms")


if __name__ == "__main__":
    main()
