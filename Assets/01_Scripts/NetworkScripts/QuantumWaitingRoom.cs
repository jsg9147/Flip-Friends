using FlipFriends.Maps;
using Photon.Deterministic;

namespace FlipFriends.Network
{
    internal static class QuantumWaitingRoom
    {
        public const int Width = 16;
        public const int Height = 9;
        public const int Bottom = -2;

        public static QuantumMapConversion CreateLayout()
        {
            var layout = new QuantumMapConversion { MinX = -Width, MaxX = Width, MinY = Bottom - 4 };
            int halfWidth = Width / 2;
            int top = Bottom + Height;
            layout.Boxes.Add(new QuantumMapBox { Center = new FPVector2(0, Bottom - 1), Size = new FPVector2(Width + 4, 2) });
            layout.Boxes.Add(new QuantumMapBox { Center = new FPVector2(0, top + 1), Size = new FPVector2(Width + 4, 2) });
            layout.Boxes.Add(new QuantumMapBox { Center = new FPVector2(-halfWidth - 1, Bottom + FP.FromString("4.5")), Size = new FPVector2(2, Height) });
            layout.Boxes.Add(new QuantumMapBox { Center = new FPVector2(halfWidth + 1, Bottom + FP.FromString("4.5")), Size = new FPVector2(2, Height) });
            for (int slot = 0; slot < QuantumGameContent.MaxPlayers; slot++)
                layout.Spawns.Add(new FPVector2(slot * 2 - 3, 0));
            return layout;
        }
    }
}
