"""Independent Python model of the C# scroll math, not a WinForms test."""
import math
import random
import unittest


def clamp(value, low, high):
    return min(high, max(low, value))


def wheel_distance(delta, lines, viewport):
    if lines == 0:
        return 0
    return delta / 120 * (max(1, viewport) if lines < 0 else 48 * lines)


def wheel_target(position, target, distance, maximum):
    if distance == 0:
        return target
    if (target - position) * distance > 0:
        target = position
    return clamp(target - distance, 0, maximum)


def advance(current, target, elapsed_ms):
    if abs(target - current) <= .75:
        return target
    nxt = current + (target - current) * (1 - math.exp(-clamp(elapsed_ms, 0, 50) / 42))
    return target if abs(target - nxt) <= .75 else nxt


class ScrollModelTests(unittest.TestCase):
    def test_wheel_modes(self):
        self.assertEqual(wheel_distance(120, 3, 800), 144)
        self.assertEqual(wheel_distance(30, 3, 800), 36)
        self.assertEqual(wheel_distance(-120, -1, 800), -800)
        self.assertEqual(wheel_distance(120, 0, 800), 0)
        self.assertEqual(wheel_target(500, 700, 144, 1000), 356)
        self.assertEqual(wheel_target(100, 200, -144, 1000), 344)

    def test_10000_random_inputs(self):
        rng = random.Random(306)
        for _ in range(10000):
            maximum = rng.randint(0, 200000)
            current, target = rng.uniform(0, maximum), rng.uniform(0, maximum)
            distance = wheel_distance(rng.choice([-240,-120,-30,30,120,240]), rng.choice([-1,0,1,3,10]), rng.randint(1,1500))
            new_target = wheel_target(current, target, distance, maximum)
            self.assertTrue(0 <= new_target <= maximum)
            if distance > 0:
                self.assertLessEqual(new_target, current)
            elif distance < 0:
                self.assertGreaterEqual(new_target, current)
            for _ in range(100):
                nxt = advance(current, new_target, rng.uniform(10, 40))
                self.assertTrue(min(current,new_target) <= nxt <= max(current,new_target))
                current = nxt
                if current == new_target:
                    break
            self.assertEqual(current, new_target)

    def test_native_bar_ranges(self):
        for width in (820,1080,1920,2560,3840):
            for h in (1,200,425,1100,1900):
                for count in (0,1,3,192,193,1000):
                    cols = max(1, (width-16)//172)
                    content = 16 + ((count+cols-1)//cols)*193 if count else 0
                    if content > h:
                        cols = max(1, (width-17-16)//172)
                        content = 16 + ((count+cols-1)//cols)*193 if count else 0
                    maximum = max(0,content-h)
                    native_max = maximum+max(1,h)-1
                    self.assertEqual(native_max-max(1,h)+1,maximum)
                    if count:
                        row = (count-1)//cols
                        self.assertLessEqual(8+row*193+5+183,maximum+h if maximum else h)


if __name__ == '__main__':
    unittest.main()
