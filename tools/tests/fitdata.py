"""Invented FIT files for the tool tests: a builder that remembers where every field went, and one activity."""
SERIAL = 3141592653
SERIAL_TWO = 2718281828
ANT = 4242
MAC = bytes([0x11, 0x22, 0x33, 0x44, 0x55, 0x66])
NAME = b"Waldo\x00xx"
INVALID = {0: 0xFF, 1: 0x7F, 2: 0xFF, 3: 0x7FFF, 4: 0xFFFF, 5: 0x7FFFFFFF, 6: 0xFFFFFFFF, 7: 0, 11: 0, 12: 0, 13: 0xFF}
ELEMENT = {0: 1, 1: 1, 2: 1, 3: 2, 4: 2, 5: 4, 6: 4, 7: 1, 11: 2, 12: 4, 13: 1}
ENUM, SINT8, UINT8, SINT16, UINT16, SINT32, UINT32, STRING, UINT16Z, UINT32Z, BYTE = 0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13

FIT_ARCH = {False: "little", True: "big"}


def crc_bitwise(data):
    """The FIT CRC-16 (CRC-16/ARC) computed bit by bit: independent of tools/fit.py."""
    crc = 0
    for byte in data:
        crc ^= byte
        for _ in range(8):
            crc = (crc >> 1) ^ 0xA001 if crc & 1 else crc >> 1
    return crc


class FitBuilder:
    """Writes an invented FIT file piece by piece and remembers where every field went (self.spots)."""

    def __init__(self, big=False):
        """An empty body; big picks the byte order of every definition."""
        self.big = big
        self.body = bytearray()
        self.defs = {}
        self.spots = []
        self.order = []
        self.found = []

    def define(self, local, number, fields, dev=()):
        """A definition message: fields are (number, size, base type) and dev are (number, size, developer index)."""
        order = FIT_ARCH[self.big]
        head = 0x40 | (0x20 if dev else 0) | local
        self.body += bytes([head, 0, int(self.big)]) + number.to_bytes(2, order) + bytes([len(fields)])
        for field in fields:
            self.body += bytes(field)
        if dev:
            self.body += bytes([len(dev)]) + b"".join(bytes(d) for d in dev)
        self.defs[local] = (number, fields, dev)

    def encode(self, value, size):
        """An int as size bytes in the file's byte order, bytes as they are."""
        return value if isinstance(value, bytes) else value.to_bytes(size, FIT_ARCH[self.big])

    def data(self, local, values, dev_values=(), header=None):
        """A data message of a defined local type: one value per field (int or bytes), then the developer values."""
        number, fields, dev = self.defs[local]
        self.order.append(number)
        self.body.append(local if header is None else header)
        for (field, size, base), value in zip(fields, values, strict=True):
            self.spots.append((number, field, len(self.body), size, base))
            self.body += self.encode(value, size)
        for (_, size, _), value in zip(dev, dev_values, strict=True):
            self.spots.append((number, "dev", len(self.body), size, None))
            self.body += self.encode(value, size)

    def compressed(self, local, values):
        """A compressed-timestamp data message of a defined local type (time offset 5)."""
        self.data(local, values, header=0x80 | (local << 5) | 5)

    def build(self, header_size=14, start=0):
        """The sealed file; self.found lists (message, field, absolute offset, size, base) of what the body holds."""
        size = len(self.body).to_bytes(4, "little")
        head = bytes([header_size, 0x20]) + (2132).to_bytes(2, "little") + size + b".FIT"
        if header_size == 14:
            head += crc_bitwise(head).to_bytes(2, "little")
        self.found = [(m, f, start + header_size + off, size, base) for m, f, off, size, base in self.spots]
        body = head + bytes(self.body)
        return body + crc_bitwise(body).to_bytes(2, "little")


def invented(big=False, header_size=14, start=0, dev=False):
    """(file bytes, builder) of an invented activity: positions, serials, a MAC, a string, an unknown message."""
    b = FitBuilder(big)
    b.define(0, 0, [(0, 1, ENUM), (1, 2, UINT16), (2, 2, UINT16), (3, 4, UINT32Z), (4, 4, UINT32)])
    b.data(0, [4, 1, 3000, SERIAL, 1000])
    b.define(1, 20, [(253, 4, UINT32), (0, 4, SINT32), (1, 4, SINT32), (2, 2, UINT16), (3, 1, UINT8),
                     (4, 1, UINT8), (5, 4, UINT32), (6, 2, UINT16), (7, 2, UINT16), (9, 2, SINT16),
                     (13, 1, SINT8), (53, 1, UINT8), (73, 4, UINT32), (78, 4, UINT32)])
    b.data(1, [1001, 523456789, 43210, 2600, 140, 80, 100000, 3000, 250, 321, 21, 128, 3001, 2601])
    b.define(2, 23, [(0, 1, UINT8), (2, 2, UINT16), (3, 4, UINT32Z), (21, 2, UINT16Z), (24, 4, UINT32Z),
                     (29, 6, BYTE), (27, 8, STRING)])
    b.data(2, [0, 1, SERIAL_TWO, ANT, SERIAL, MAC, NAME])
    b.define(3, 233, [(0, 4, BYTE)])
    b.data(3, [bytes([9, 8, 7, 6])])
    b.data(1, [1002, 523456790, 43211, 2601, 141, 81, 100003, 3001, 251, 322, 22, 129, 3002, 2602])
    b.compressed(1, [1003, 523456791, 43212, 2602, 142, 82, 100006, 3002, 252, 323, 23, 130, 3003, 2603])
    b.define(5, 19, [(3, 4, SINT32), (9, 4, UINT32), (15, 1, UINT8), (21, 2, UINT16), (24, 1, ENUM)])
    b.data(5, [523456789, 5000, 150, 77, 3])
    b.define(6, 18, [(29, 4, SINT32), (22, 2, UINT16), (84, 8, STRING)])
    b.data(6, [523456789, 78, NAME])
    b.define(7, 225, [(3, 2, UINT16), (4, 2, UINT16), (254, 4, UINT32), (12, 2, UINT16)])
    b.data(7, [10, 4000, 1004, 999])
    if dev:
        b.define(4, 20, [(3, 1, UINT8)], dev=[(0, 2, 0)])
        b.data(4, [120], dev_values=[bytes([0x12, 0x34])])
    return b.build(header_size, start), b
