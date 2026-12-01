using System.Collections.Generic;

namespace RedDragon.Core.Models
{
    public sealed record KeyDefinition(
        string Id,
        string Label,
        string? FnLabel,
        int Row,
        int Col,
        int LedIndex,
        double XUnits,
        double YUnits,
        double WidthUnits,
        double HeightUnits,
        int VirtualKeyCode,
        string Zone);

    public static class K630Layout
    {
        public const int MatrixLedCount = 126; // 6 rows * 21 cols (0..125)
        public const double TotalWidthUnits = 15.0;
        public const double TotalHeightUnits = 5.0;

        /// <summary>
        /// Exact 61-key ANSI layout and hardware LED matrix indices verified against
        /// Skins\Main.ini, Redragon K630-RGB.exe keymap tables, and live CMD 0x10 readback.
        /// </summary>
        public static IReadOnlyList<KeyDefinition> Keys { get; } = BuildKeys();

        private static IReadOnlyList<KeyDefinition> BuildKeys()
        {
            var list = new List<KeyDefinition>(61);

            // Row 1 (Y = 0): 14 keys, LED indices 21..34
            list.Add(new("KEY_001", "Esc", "~", 1, 0, 21, 0.00, 0.0, 1.00, 1.0, 0x1B, "Modifiers"));
            list.Add(new("KEY_002", "1", "F1", 1, 1, 22, 1.00, 0.0, 1.00, 1.0, 0x31, "Numbers"));
            list.Add(new("KEY_003", "2", "F2", 1, 2, 23, 2.00, 0.0, 1.00, 1.0, 0x32, "Numbers"));
            list.Add(new("KEY_004", "3", "F3", 1, 3, 24, 3.00, 0.0, 1.00, 1.0, 0x33, "Numbers"));
            list.Add(new("KEY_005", "4", "F4", 1, 4, 25, 4.00, 0.0, 1.00, 1.0, 0x34, "Numbers"));
            list.Add(new("KEY_006", "5", "F5", 1, 5, 26, 5.00, 0.0, 1.00, 1.0, 0x35, "Numbers"));
            list.Add(new("KEY_007", "6", "F6", 1, 6, 27, 6.00, 0.0, 1.00, 1.0, 0x36, "Numbers"));
            list.Add(new("KEY_008", "7", "F7", 1, 7, 28, 7.00, 0.0, 1.00, 1.0, 0x37, "Numbers"));
            list.Add(new("KEY_009", "8", "F8", 1, 8, 29, 8.00, 0.0, 1.00, 1.0, 0x38, "Numbers"));
            list.Add(new("KEY_00A", "9", "F9", 1, 9, 30, 9.00, 0.0, 1.00, 1.0, 0x39, "Numbers"));
            list.Add(new("KEY_00B", "0", "F10", 1, 10, 31, 10.00, 0.0, 1.00, 1.0, 0x30, "Numbers"));
            list.Add(new("KEY_00C", "-", "F11", 1, 11, 32, 11.00, 0.0, 1.00, 1.0, 0xBD, "Symbols"));
            list.Add(new("KEY_00D", "=", "F12", 1, 12, 33, 12.00, 0.0, 1.00, 1.0, 0xBB, "Symbols"));
            list.Add(new("KEY_00E", "Backspace", null, 1, 13, 34, 13.00, 0.0, 2.00, 1.0, 0x08, "Modifiers"));

            // Row 2 (Y = 1): 14 keys, LED indices 42..55
            list.Add(new("KEY_00F", "Tab", null, 2, 0, 42, 0.00, 1.0, 1.50, 1.0, 0x09, "Modifiers"));
            list.Add(new("KEY_010", "Q", null, 2, 1, 43, 1.50, 1.0, 1.00, 1.0, 0x51, "Alphas"));
            list.Add(new("KEY_011", "W", "Up", 2, 2, 44, 2.50, 1.0, 1.00, 1.0, 0x57, "WASD"));
            list.Add(new("KEY_012", "E", null, 2, 3, 45, 3.50, 1.0, 1.00, 1.0, 0x45, "Alphas"));
            list.Add(new("KEY_013", "R", null, 2, 4, 46, 4.50, 1.0, 1.00, 1.0, 0x52, "Alphas"));
            list.Add(new("KEY_014", "T", null, 2, 5, 47, 5.50, 1.0, 1.00, 1.0, 0x54, "Alphas"));
            list.Add(new("KEY_015", "Y", null, 2, 6, 48, 6.50, 1.0, 1.00, 1.0, 0x59, "Alphas"));
            list.Add(new("KEY_016", "U", null, 2, 7, 49, 7.50, 1.0, 1.00, 1.0, 0x55, "Alphas"));
            list.Add(new("KEY_017", "I", "PrtSc", 2, 8, 50, 8.50, 1.0, 1.00, 1.0, 0x49, "Alphas"));
            list.Add(new("KEY_018", "O", "ScrLk", 2, 9, 51, 9.50, 1.0, 1.00, 1.0, 0x4F, "Alphas"));
            list.Add(new("KEY_019", "P", "Pause", 2, 10, 52, 10.50, 1.0, 1.00, 1.0, 0x50, "Alphas"));
            list.Add(new("KEY_01A", "[", "Home", 2, 11, 53, 11.50, 1.0, 1.00, 1.0, 0xDB, "Symbols"));
            list.Add(new("KEY_01B", "]", "End", 2, 12, 54, 12.50, 1.0, 1.00, 1.0, 0xDD, "Symbols"));
            list.Add(new("KEY_02B", "\\", "Ins", 2, 13, 55, 13.50, 1.0, 1.50, 1.0, 0xDC, "Symbols"));

            // Row 3 (Y = 2): 13 keys, LED indices 63..74, 76
            list.Add(new("KEY_03A", "Caps", null, 3, 0, 63, 0.00, 2.0, 1.75, 1.0, 0x14, "Modifiers"));
            list.Add(new("KEY_01E", "A", "Left", 3, 1, 64, 1.75, 2.0, 1.00, 1.0, 0x41, "WASD"));
            list.Add(new("KEY_01F", "S", "Down", 3, 2, 65, 2.75, 2.0, 1.00, 1.0, 0x53, "WASD"));
            list.Add(new("KEY_020", "D", "Right", 3, 3, 66, 3.75, 2.0, 1.00, 1.0, 0x44, "WASD"));
            list.Add(new("KEY_021", "F", null, 3, 4, 67, 4.75, 2.0, 1.00, 1.0, 0x46, "Alphas"));
            list.Add(new("KEY_022", "G", null, 3, 5, 68, 5.75, 2.0, 1.00, 1.0, 0x47, "Alphas"));
            list.Add(new("KEY_023", "H", null, 3, 6, 69, 6.75, 2.0, 1.00, 1.0, 0x48, "Alphas"));
            list.Add(new("KEY_024", "J", null, 3, 7, 70, 7.75, 2.0, 1.00, 1.0, 0x4A, "Alphas"));
            list.Add(new("KEY_025", "K", "PgUp", 3, 8, 71, 8.75, 2.0, 1.00, 1.0, 0x4B, "Alphas"));
            list.Add(new("KEY_026", "L", "PgDn", 3, 9, 72, 9.75, 2.0, 1.00, 1.0, 0x4C, "Alphas"));
            list.Add(new("KEY_027", ";", null, 3, 10, 73, 10.75, 2.0, 1.00, 1.0, 0xBA, "Symbols"));
            list.Add(new("KEY_028", "'", null, 3, 11, 74, 11.75, 2.0, 1.00, 1.0, 0xDE, "Symbols"));
            list.Add(new("KEY_01C", "Enter", null, 3, 13, 76, 12.75, 2.0, 2.25, 1.0, 0x0D, "Modifiers"));

            // Row 4 (Y = 3): 12 keys, LED indices 84, 86..95, 97
            list.Add(new("KEY_02A", "Shift", null, 4, 0, 84, 0.00, 3.0, 2.25, 1.0, 0xA0, "Modifiers"));
            list.Add(new("KEY_02C", "Z", null, 4, 2, 86, 2.25, 3.0, 1.00, 1.0, 0x5A, "Alphas"));
            list.Add(new("KEY_02D", "X", null, 4, 3, 87, 3.25, 3.0, 1.00, 1.0, 0x58, "Alphas"));
            list.Add(new("KEY_02E", "C", null, 4, 4, 88, 4.25, 3.0, 1.00, 1.0, 0x43, "Alphas"));
            list.Add(new("KEY_02F", "V", null, 4, 5, 89, 5.25, 3.0, 1.00, 1.0, 0x56, "Alphas"));
            list.Add(new("KEY_030", "B", null, 4, 6, 90, 6.25, 3.0, 1.00, 1.0, 0x42, "Alphas"));
            list.Add(new("KEY_031", "N", null, 4, 7, 91, 7.25, 3.0, 1.00, 1.0, 0x4E, "Alphas"));
            list.Add(new("KEY_032", "M", null, 4, 8, 92, 8.25, 3.0, 1.00, 1.0, 0x4D, "Alphas"));
            list.Add(new("KEY_033", ",", null, 4, 9, 93, 9.25, 3.0, 1.00, 1.0, 0xBC, "Symbols"));
            list.Add(new("KEY_034", ".", "Del", 4, 10, 94, 10.25, 3.0, 1.00, 1.0, 0xBE, "Symbols"));
            list.Add(new("KEY_035", "/", null, 4, 11, 95, 11.25, 3.0, 1.00, 1.0, 0xBF, "Symbols"));
            list.Add(new("KEY_036", "R Shift", null, 4, 13, 97, 12.25, 3.0, 2.75, 1.0, 0xA1, "Modifiers"));

            // Row 5 (Y = 4): 8 keys, LED indices 105, 106, 107, 111, 115, 116, 117, 118
            list.Add(new("KEY_01D", "Ctrl", null, 5, 0, 105, 0.00, 4.0, 1.25, 1.0, 0xA2, "Modifiers"));
            list.Add(new("KEY_0DB", "Win", null, 5, 1, 106, 1.25, 4.0, 1.25, 1.0, 0x5B, "Modifiers"));
            list.Add(new("KEY_038", "Alt", null, 5, 2, 107, 2.50, 4.0, 1.25, 1.0, 0xA4, "Modifiers"));
            list.Add(new("KEY_039", "Space", null, 5, 6, 111, 3.75, 4.0, 6.25, 1.0, 0x20, "Space"));
            list.Add(new("KEY_0B8", "R Alt", null, 5, 10, 115, 10.00, 4.0, 1.25, 1.0, 0xA5, "Modifiers"));
            list.Add(new("KEY_FN",  "Fn", null, 5, 11, 116, 11.25, 4.0, 1.25, 1.0, 0x00, "Modifiers"));
            list.Add(new("KEY_0DD", "Menu", null, 5, 12, 117, 12.50, 4.0, 1.25, 1.0, 0x5D, "Modifiers"));
            list.Add(new("KEY_09D", "R Ctrl", null, 5, 13, 118, 13.75, 4.0, 1.25, 1.0, 0xA3, "Modifiers"));

            return list.AsReadOnly();
        }
    }
}
