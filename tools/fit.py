"""A small FIT file walker, a keep-list scrub and the FIT CRC. See docs/infra/DATA.md ("make samples").

`walk` reads the records of every chained file in a FIT byte string and raises FitError (naming an offset, never a
value) on anything the protocol does not allow. `scrub` keeps the bytes of the training fields of KEEP and overwrites
every other field, every developer field and every undocumented message with the invalid value of its base type;
sizes never change and the CRC of every file is written again. Imported by check.py and samples.py; imports neither.
"""
import io
import struct
import zipfile
from typing import NamedTuple

HEADER_SIZES = (12, 14)
SIGNATURE = b".FIT"
CRC_TABLE = (0x0000, 0xCC01, 0xD801, 0x1400, 0xF001, 0x3C00, 0x2800, 0xE401,
             0xA001, 0x6C00, 0x7800, 0xB401, 0x5000, 0x9C01, 0x8801, 0x4400)
COMPRESSED = 0x80
DEFINITION = 0x40
DEVELOPER = 0x20
LOCAL_TYPE = 0x0F
BASE_MASK = 0x1F
# base type number: (element size, invalid value); strings and the z types are invalid at 0
BASE_TYPES = {0: (1, 0xFF), 1: (1, 0x7F), 2: (1, 0xFF), 3: (2, 0x7FFF), 4: (2, 0xFFFF), 5: (4, 0x7FFFFFFF),
              6: (4, 0xFFFFFFFF), 7: (1, 0), 8: (4, 0xFFFFFFFF), 9: (8, 0xFFFFFFFFFFFFFFFF), 10: (1, 0), 11: (2, 0),
              12: (4, 0), 13: (1, 0xFF), 14: (8, 0x7FFFFFFFFFFFFFFF), 15: (8, 0xFFFFFFFFFFFFFFFF), 16: (8, 0)}
DEVELOPER_FILL = 0xFF
TEXT_TYPES = (7, 13)  # string and byte: free text or ids, never kept even on a kept number
SERIAL_TYPES = (12, 16)  # uint32z and uint64z: the base types of serial numbers
MIN_SECRET = 1 << 24  # a smaller value is a count or a flag: it occurs by chance, the scrub removes it anyway
# global message number: the field numbers whose bytes survive (names are asserted by tests/test_fit.py)
KEEP = {
    0: frozenset((0, 1, 2, 4)),
    12: frozenset((0, 1)),
    18: frozenset((0, 1, 2, 5, 6, 7, 8, 9, 11, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 124, 125, 253, 254)),
    19: frozenset((0, 1, 2, 7, 8, 9, 11, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 25, 39, 110, 111, 253, 254)),
    20: frozenset((2, 3, 4, 5, 6, 7, 53, 73, 78, 253)),
    21: frozenset((0, 1, 3, 4, 253)),
    23: frozenset((0, 1, 2, 4, 5, 25, 253)),
    34: frozenset((0, 1, 2, 3, 4, 5, 6, 253)),
    216: frozenset(range(16)) | {253},
    225: frozenset((0, 3, 4, 5, 6, 7, 8, 9, 10, 11, 254)),
    312: frozenset((0, 1, 2, 3, 4, 9, 13, 14, 25, 26, 27, 28, 74, 78, 110, 254)),
    313: frozenset((0, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 65, 77, 254)),
}
# kept fields that are arrays on purpose: the zone times of time_in_zone, the exercise category and subtype of a set
ARRAYS = {216: KEEP[216], 225: frozenset((7, 8))}


class FitError(Exception):
    """The bytes are not a FIT file this module accepts; the message names an offset, never a value."""


class Field(NamedTuple):
    """One field of a data message: its number, base type number, absolute offset and size in bytes."""

    number: int
    base: int
    offset: int
    size: int


class Message(NamedTuple):
    """One data message: global number, byte order, fields and developer fields as (offset, size)."""

    number: int
    big: bool
    fields: tuple
    dev: tuple


class Definition(NamedTuple):
    """A local message type: global number, byte order, (number, size, base) fields and developer (number, size)."""

    number: int
    big: bool
    fields: tuple
    dev: tuple


def crc16(data, crc=0):
    """The FIT CRC-16 of data, continuing from crc."""
    for byte in data:
        crc = (crc >> 4) & 0x0FFF ^ CRC_TABLE[crc & 0xF] ^ CRC_TABLE[byte & 0xF]
        crc = (crc >> 4) & 0x0FFF ^ CRC_TABLE[crc & 0xF] ^ CRC_TABLE[byte >> 4]
    return crc


def files(data):
    """[(start, header size, end of data)] of every chained file; verifies the signature and both CRCs."""
    found = []
    pos = 0
    while pos < len(data) or not found:
        found.append(one_file(data, pos))
        pos = found[-1][2] + 2
    return found


def one_file(data, pos):
    """(start, header size, end of data) of the file at pos; FitError on a bad header or CRC."""
    size = data[pos] if pos < len(data) else 0
    if size not in HEADER_SIZES or pos + size > len(data) or data[pos + 8:pos + 12] != SIGNATURE:
        raise FitError("not a FIT file header at offset %d" % pos)
    end = pos + size + struct.unpack_from("<I", data, pos + 4)[0]
    if end + 2 > len(data):
        raise FitError("the file is truncated: its data ends past offset %d" % len(data))
    if size == 14 and struct.unpack_from("<H", data, pos + 12)[0] not in (0, crc16(data[pos:pos + 12])):
        raise FitError("bad header CRC at offset %d" % (pos + 12))
    if struct.unpack_from("<H", data, end)[0] != crc16(data[pos:end]):
        raise FitError("bad file CRC at offset %d" % end)
    return pos, size, end


class Reader:
    """Walks the records between pos and end of one file and yields its data messages."""

    def __init__(self, data, pos, end):
        """The bytes and the range of the records."""
        self.data = data
        self.pos = pos
        self.end = end
        self.types = {}

    def take(self, count):
        """The offset of the next count bytes, which are consumed; FitError past the end of the records."""
        start = self.pos
        if start + count > self.end:
            raise FitError("a record runs past the end of the data at offset %d" % start)
        self.pos += count
        return start

    def __iter__(self):
        """Every data message in order (definitions only update the local types)."""
        while self.pos < self.end:
            head = self.data[self.take(1)]
            if head & COMPRESSED:
                yield self.message((head >> 5) & 3)
            elif head & DEFINITION:
                self.define(head)
            else:
                yield self.message(head & LOCAL_TYPE)

    def define(self, head):
        """Read a definition message (head holds the developer bit and the local type)."""
        start = self.take(5)
        big = self.data[start + 1] == 1
        if self.data[start + 1] > 1:
            raise FitError("unknown architecture at offset %d" % (start + 1))
        number = int.from_bytes(self.data[start + 2:start + 4], "big" if big else "little")
        fields = self.entries(self.data[start + 4])
        dev = ()
        if head & DEVELOPER:
            dev = tuple((n, s) for n, s, _ in self.entries(self.data[self.take(1)], developer=True))
        self.types[head & LOCAL_TYPE] = Definition(number, big, fields, dev)

    def entries(self, count, developer=False):
        """The (number, size, base type) triples of a definition; the base type is checked unless developer."""
        start = self.take(3 * count)
        found = []
        for at in range(start, start + 3 * count, 3):
            number, size, base = self.data[at:at + 3]
            base &= BASE_MASK
            if not developer and (base not in BASE_TYPES or size % BASE_TYPES[base][0]):
                raise FitError("unusable field definition at offset %d" % at)
            found.append((number, size, base))
        return tuple(found)

    def message(self, local):
        """The data message of a local type: the fields' offsets are taken in definition order."""
        known = self.types.get(local)
        if known is None:
            raise FitError("unknown local message type at offset %d" % (self.pos - 1))
        fields = []
        for number, size, base in known.fields:
            fields.append(Field(number, base, self.take(size), size))
        dev = tuple((self.take(size), size) for _, size in known.dev)
        return Message(known.number, known.big, tuple(fields), dev)


def walk(data):
    """Every data message of every chained file in data (FitError on anything the protocol does not allow)."""
    for start, size, end in files(data):
        yield from Reader(data, start + size, end)


def blank(field, big):
    """The invalid value of a field's base type, repeated per element, in the definition's byte order."""
    element, invalid = BASE_TYPES[field.base]
    return invalid.to_bytes(element, "big" if big else "little") * (field.size // element)


def kept(message, field):
    """True for a field on the keep-list that is one number: no string, byte or array (ARRAYS excepted)."""
    if field.number not in KEEP.get(message.number, ()) or field.base in TEXT_TYPES:
        return False
    return field.number in ARRAYS.get(message.number, ()) or field.size == BASE_TYPES[field.base][0]


def dropped(message):
    """The fields of a message that are not kept."""
    return [field for field in message.fields if not kept(message, field)]


def scrub(data):
    """The bytes with every field outside KEEP and every developer field invalid and the CRCs written again."""
    out = bytearray(data)
    for message in walk(data):
        for field in dropped(message):
            out[field.offset:field.offset + field.size] = blank(field, message.big)
        for offset, size in message.dev:
            out[offset:offset + size] = bytes([DEVELOPER_FILL]) * size
    for start, _, end in files(data):
        out[end:end + 2] = struct.pack("<H", crc16(out[start:end]))
    return bytes(out)


def has_developer(data):
    """True when any message of the file carries a developer field."""
    return any(message.dev for message in walk(data))


def unclean(data):
    """[(message, field)] of the fields outside KEEP that hold a value, (message, None) for a developer field."""
    found = []
    for message in walk(data):
        for field in dropped(message):
            if data[field.offset:field.offset + field.size] != blank(field, message.big):
                found.append((message.number, field.number))
        if message.dev:
            found.append((message.number, None))
    return list(dict.fromkeys(found))


def secrets(data):
    """The raw bytes of every large 4- and 8-byte z value (serial numbers) outside KEEP, in the file's byte order."""
    found = []
    for message in walk(data):
        for field in dropped(message):
            raw = data[field.offset:field.offset + field.size]
            if field.base in SERIAL_TYPES and raw != blank(field, message.big):
                step = BASE_TYPES[field.base][0]
                found += [raw[i:i + step] for i in range(0, field.size, step)
                          if int.from_bytes(raw[i:i + step], "big" if message.big else "little") >= MIN_SECRET]
    return list(dict.fromkeys(found))


FIT_ZIP_TIME = (1980, 1, 1, 0, 0, 0)
FIT_ZIP_LEVEL = 9
FIT_ZIP_ATTRIBUTES = 0o644 << 16
UNIX = 3


def fit_zip(name, data):
    """The bytes of a zip holding one member, with fixed time, attributes, level and no comment."""
    info = zipfile.ZipInfo(name, FIT_ZIP_TIME)
    info.compress_type = zipfile.ZIP_DEFLATED
    info.external_attr = FIT_ZIP_ATTRIBUTES
    info.create_system = UNIX
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as archive:
        archive.writestr(info, data, compresslevel=FIT_ZIP_LEVEL)
    return buffer.getvalue()
