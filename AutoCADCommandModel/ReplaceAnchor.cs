namespace AutoCADCommandModel
{
    public enum ReplaceScope
    {
        One,
        All
    }

    public enum ReplaceAnchor
    {
        LowerLeft,
        LowerRight,
        UpperLeft,
        UpperRight,
        Center
    }

    public static class ReplaceAnchorPoint
    {
        public static Xyz At(Xyz min, Xyz max, ReplaceAnchor anchor)
        {
            switch (anchor)
            {
                case ReplaceAnchor.LowerLeft:
                    return new Xyz(min.X, min.Y, min.Z);
                case ReplaceAnchor.LowerRight:
                    return new Xyz(max.X, min.Y, min.Z);
                case ReplaceAnchor.UpperLeft:
                    return new Xyz(min.X, max.Y, min.Z);
                case ReplaceAnchor.UpperRight:
                    return new Xyz(max.X, max.Y, min.Z);
                case ReplaceAnchor.Center:
                    return new Xyz((min.X + max.X) / 2, (min.Y + max.Y) / 2, (min.Z + max.Z) / 2);
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(anchor));
            }
        }
    }
}
