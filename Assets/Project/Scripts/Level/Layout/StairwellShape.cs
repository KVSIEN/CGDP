namespace CGD.Level
{
    // How a stairwell's stairs climb its shaft (LevelStairwell).
    public enum StairwellShape
    {
        // One flight the shaft's length.
        Straight,
        // Two flights side by side round a landing, a wall between them, a nook under the upper one.
        Switchback,
        // Two flights round a landing with an open well between them: railed, seen across and
        // dropped down (a one-way way down), the stairs on solid blocks.
        OpenWell,
    }
}
