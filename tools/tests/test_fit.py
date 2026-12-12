"""Tests for tools/fit.py on invented FIT files built piece by piece: walker, keep-list scrub, CRC."""
import unittest

from fitdata import ANT, ELEMENT, INVALID, MAC, NAME, SERIAL, SERIAL_TWO, FitBuilder, crc_bitwise, invented

from helpers import fit

# The keep-list by SDK profile name (profile 21.202): the numbers must equal fit.KEEP.
KEPT_NAMES = {
    0: {"type": 0, "manufacturer": 1, "product": 2, "time_created": 4},
    23: {"device_index": 0, "device_type": 1, "manufacturer": 2, "product": 4, "software_version": 5,
         "source_type": 25, "timestamp": 253},
    20: {"heart_rate": 3, "cadence": 4, "distance": 5, "speed": 6, "power": 7,
         "fractional_cadence": 53, "enhanced_speed": 73, "timestamp": 253},
    21: {"event": 0, "event_type": 1, "data": 3, "event_group": 4, "timestamp": 253},
    34: {"total_timer_time": 0, "num_sessions": 1, "type": 2, "event": 3, "event_type": 4, "local_timestamp": 5,
         "event_group": 6, "timestamp": 253},
    12: {"sport": 0, "sub_sport": 1},
    18: {"event": 0, "event_type": 1, "start_time": 2, "sport": 5, "sub_sport": 6, "total_elapsed_time": 7,
         "total_timer_time": 8, "total_distance": 9, "total_calories": 11, "avg_speed": 14, "max_speed": 15,
         "avg_heart_rate": 16, "max_heart_rate": 17, "avg_cadence": 18, "max_cadence": 19, "avg_power": 20,
         "max_power": 21, "enhanced_avg_speed": 124,
         "enhanced_max_speed": 125, "message_index": 254, "timestamp": 253},
    19: {"event": 0, "event_type": 1, "start_time": 2, "total_elapsed_time": 7, "total_timer_time": 8,
         "total_distance": 9, "total_calories": 11, "avg_speed": 13, "max_speed": 14, "avg_heart_rate": 15,
         "max_heart_rate": 16, "avg_cadence": 17, "max_cadence": 18, "avg_power": 19, "max_power": 20,
         "sport": 25, "sub_sport": 39, "enhanced_avg_speed": 110,
         "enhanced_max_speed": 111, "message_index": 254, "timestamp": 253},
    225: {"duration": 0, "repetitions": 3, "weight": 4, "set_type": 5, "start_time": 6, "category": 7,
          "category_subtype": 8, "weight_display_unit": 9, "message_index": 10, "wkt_step_index": 11,
          "timestamp": 254},
    312: {"split_type": 0, "total_elapsed_time": 1, "total_timer_time": 2, "total_distance": 3, "avg_speed": 4,
          "start_time": 9, "max_speed": 25, "end_time": 27, "total_calories": 28, "active_time": 78,
          "total_moving_time": 110, "message_index": 254},
    313: {"split_type": 0, "num_splits": 3, "total_timer_time": 4, "total_distance": 5, "avg_speed": 6,
          "max_speed": 7, "avg_heart_rate": 10, "max_heart_rate": 11, "total_calories": 13, "active_time": 65,
          "total_moving_time": 77,
          "message_index": 254},
    216: {"reference_mesg": 0, "reference_index": 1, "time_in_hr_zone": 2, "time_in_speed_zone": 3,
          "time_in_cadence_zone": 4, "time_in_power_zone": 5, "hr_zone_high_boundary": 6,
          "speed_zone_high_boundary": 7, "cadence_zone_high_bondary": 8, "power_zone_high_boundary": 9,
          "hr_calc_type": 10, "max_heart_rate": 11, "resting_heart_rate": 12, "threshold_heart_rate": 13,
          "pwr_calc_type": 14, "functional_threshold_power": 15, "timestamp": 253},
}
KEPT = {(message, number) for message, names in KEPT_NAMES.items() for number in names.values()}


class WalkTest(unittest.TestCase):
    def test_both_header_sizes_and_byte_orders_give_every_message_in_order(self):
        for header_size in (12, 14):
            for big in (False, True):
                data, b = invented(big, header_size, dev=True)
                self.assertEqual([m.number for m in fit.walk(data)], b.order, (header_size, big))

    def test_a_walked_field_is_where_the_builder_put_it(self):
        for big in (False, True):
            data, b = invented(big)
            walked = [(m.number, f.number, f.offset, f.size, f.base) for m in fit.walk(data) for f in m.fields]
            self.assertEqual(walked, [spot for spot in b.found if spot[1] != "dev"])

    def test_developer_fields_are_listed_and_flagged(self):
        data, b = invented(dev=True)
        self.assertTrue(fit.has_developer(data))
        self.assertFalse(fit.has_developer(invented()[0]))
        dev = [m for m in fit.walk(data) if m.dev]
        self.assertEqual([(o, s) for o, s in dev[0].dev], [(o, s) for _, f, o, s, _ in b.found if f == "dev"])

    def test_two_chained_files_are_both_walked_and_both_get_a_valid_crc(self):
        first, one = invented()
        second, two = invented(True, 12, start=len(first))
        data = first + second
        self.assertEqual([m.number for m in fit.walk(data)], one.order + two.order)
        clean = fit.scrub(data)
        self.assertEqual(crc_bitwise(clean[:len(first)]), 0)
        self.assertEqual(crc_bitwise(clean[len(first):]), 0)

    def test_a_bad_crc_a_truncation_and_an_unknown_local_type_are_errors(self):
        data, b = invented()
        flipped = data[:-1] + bytes([data[-1] ^ 1])
        for broken in (flipped, data[:-5], data[:5], b"", data + b"\x00", data[:8] + b"XXXX" + data[12:]):
            with self.assertRaises(fit.FitError, msg=len(broken)):
                list(fit.walk(broken))
        b.body += bytes([9])
        with self.assertRaises(fit.FitError):
            list(fit.walk(b.build()))

    def test_an_odd_field_size_and_an_unknown_architecture_are_errors(self):
        for size, arch in ((3, 0), (2, 2)):
            b = FitBuilder()
            b.define(0, 20, [(3, size, 4)])
            b.body[2] = arch
            with self.assertRaises(fit.FitError, msg=(size, arch)):
                list(fit.walk(b.build()))

    def test_a_bad_header_crc_is_an_error_and_a_zero_one_is_not(self):
        data, _ = invented()
        bad = data[:12] + b"\x01\x02" + data[14:-2]
        with self.assertRaises(fit.FitError):
            list(fit.walk(bad + crc_bitwise(bad).to_bytes(2, "little")))
        zero = data[:12] + b"\x00\x00" + data[14:-2]
        zero += crc_bitwise(zero).to_bytes(2, "little")
        self.assertEqual(len(list(fit.walk(zero))), len(list(fit.walk(data))))

    def test_errors_name_an_offset_and_never_a_value(self):
        data, _ = invented()
        with self.assertRaises(fit.FitError) as caught:
            list(fit.walk(data[:-1] + b"\x00"))
        self.assertRegex(str(caught.exception), r"offset \d+")
        self.assertNotIn(str(SERIAL), str(caught.exception))

    def test_crc16_matches_the_bitwise_one(self):
        for blob in (b"", b"abc", bytes(range(256)) * 3):
            self.assertEqual(fit.crc16(blob), crc_bitwise(blob))


class ScrubTest(unittest.TestCase):
    def expected(self, big, spot, original):
        """The bytes a field must hold after the scrub, from the independent tables above."""
        message, number, offset, size, base = spot
        if (message, number) in KEPT:
            return original[offset:offset + size]
        if base is None:
            return b"\xff" * size
        order = "big" if big else "little"
        return (INVALID[base] & (2 ** (8 * ELEMENT[base]) - 1)).to_bytes(ELEMENT[base], order) * (size // ELEMENT[base])

    def test_kept_fields_keep_their_bytes_and_every_other_field_is_invalid(self):
        for big in (False, True):
            for header_size in (12, 14):
                data, b = invented(big, header_size, dev=True)
                clean = fit.scrub(data)
                self.assertEqual(len(clean), len(data))
                for spot in b.found:
                    _, _, offset, size, _ = spot
                    self.assertEqual(clean[offset:offset + size], self.expected(big, spot, data), (big, spot[:2]))

    def test_no_elevation_field_is_kept(self):
        elevation = ((20, 2), (20, 78), (18, 22), (18, 23), (19, 21), (19, 22), (312, 13), (312, 14), (312, 26),
                     (312, 74), (313, 8), (313, 9), (313, 12))
        for message, number in elevation:
            self.assertNotIn(number, fit.KEEP[message], (message, number))

    def test_the_known_kept_fields_are_in_the_output_with_their_values(self):
        data, b = invented()
        clean = fit.scrub(data)
        kept = {(m, f): clean[o:o + s] for m, f, o, s, _ in b.found}
        self.assertEqual(int.from_bytes(kept[(20, 3)], "little"), 142)
        self.assertEqual(int.from_bytes(kept[(20, 7)], "little"), 252)
        self.assertEqual(kept[(20, 78)], bytes([0xFF, 0xFF, 0xFF, 0xFF]))
        self.assertEqual(kept[(19, 21)], bytes([0xFF, 0xFF]))
        self.assertEqual(int.from_bytes(kept[(225, 3)], "little"), 10)
        self.assertEqual(kept[(20, 0)], bytes([0xFF, 0xFF, 0xFF, 0x7F]))

    def test_everything_outside_the_fields_and_the_crc_is_unchanged(self):
        data, b = invented(dev=True)
        clean = fit.scrub(data)
        inside = {i for _, _, o, s, _ in b.found for i in range(o, o + s)} | {len(data) - 2, len(data) - 1}
        self.assertEqual([i for i in range(len(data)) if i not in inside and clean[i] != data[i]], [])

    def test_the_crc_verifies_and_a_scrub_is_idempotent(self):
        data, _ = invented()
        clean = fit.scrub(data)
        self.assertEqual(crc_bitwise(clean), 0)
        self.assertEqual(fit.scrub(clean), clean)

    def test_the_secrets_are_in_the_input_and_gone_from_the_output(self):
        for big in (False, True):
            data, _ = invented(big)
            clean = fit.scrub(data)
            order = "big" if big else "little"
            for value in (SERIAL, SERIAL_TWO):
                raw = value.to_bytes(4, order)
                self.assertIn(raw, data)
                self.assertNotIn(raw, clean)
                self.assertIn(raw, fit.secrets(data))
            for raw in (MAC, NAME[:5], ANT.to_bytes(2, order)):
                self.assertIn(raw, data)
            self.assertNotIn(MAC, clean)
            self.assertNotIn(b"Waldo", clean)
            self.assertEqual(fit.secrets(clean), [])

    def test_a_small_z_value_is_a_flag_not_a_secret(self):
        b = FitBuilder()
        b.define(0, 26, [(5, 4, 12), (6, 4, 12)])
        b.data(0, [5, SERIAL])
        data = b.build()
        self.assertEqual(fit.secrets(data), [SERIAL.to_bytes(4, "little")])
        self.assertEqual(fit.unclean(fit.scrub(data)), [])

    def test_a_string_or_byte_field_on_a_kept_number_is_not_kept(self):
        b = FitBuilder()
        b.define(0, 20, [(3, 5, 7), (5, 8, 13), (6, 2, 4)])
        b.data(0, [b"abcd\x00", b"12345678", 77])
        clean = fit.scrub(b.build())
        self.assertNotIn(b"abcd", clean)
        self.assertNotIn(b"12345678", clean)
        self.assertEqual(clean[b.found[2][2]:b.found[2][2] + 2], (77).to_bytes(2, "little"))
        self.assertEqual(fit.unclean(b.build()), [(20, 3), (20, 5)])

    def test_a_kept_number_written_as_an_array_is_not_kept_except_in_time_in_zone(self):
        b = FitBuilder()
        b.define(0, 20, [(5, 24, 6), (6, 2, 4)])
        b.data(0, [b"secret-text-in-array-ok!", 77])
        b.define(1, 216, [(2, 8, 6)])
        b.data(1, [bytes(range(1, 9))])
        data = b.build()
        clean = fit.scrub(data)
        self.assertNotIn(b"secret", clean)
        self.assertIn(bytes(range(1, 9)), clean)
        self.assertEqual(fit.unclean(data), [(20, 5)])

    def test_a_sets_exercise_category_arrays_are_kept(self):
        b = FitBuilder()
        b.define(0, 225, [(7, 6, 4), (8, 6, 4), (3, 2, 4)])
        b.data(0, [bytes([1, 0, 2, 0, 3, 0]), bytes([4, 0, 5, 0, 6, 0]), 10])
        self.assertEqual(fit.scrub(b.build()), b.build())
        self.assertEqual(fit.unclean(b.build()), [])

    def test_unclean_names_message_and_field_never_a_value(self):
        data, _ = invented(dev=True)
        found = fit.unclean(data)
        self.assertIn((23, 3), found)
        self.assertIn((23, 29), found)
        self.assertIn((233, 0), found)
        self.assertIn((20, 0), found)
        self.assertIn((20, None), found)
        self.assertNotIn((20, 3), found)
        self.assertEqual(fit.unclean(fit.scrub(invented()[0])), [])

    def test_the_keep_list_is_the_documented_one(self):
        self.assertEqual({m: set(f) for m, f in fit.KEEP.items()}, {m: set(n.values()) for m, n in KEPT_NAMES.items()})
        for message, number in ((20, 0), (20, 1), (312, 21), (312, 22), (312, 23), (312, 24), (23, 3)):
            self.assertNotIn(number, fit.KEEP.get(message, ()))


if __name__ == "__main__":
    unittest.main()
