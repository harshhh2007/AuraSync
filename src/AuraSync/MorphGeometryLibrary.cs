using System.Windows.Media;

namespace AuraSync
{
    public static class MorphGeometryLibrary
    {
        public static bool IsSupported(
            SceneObjectType type)
        {
            return type switch
            {
                SceneObjectType.Heart => true,

                SceneObjectType.Star => true,

                SceneObjectType.Moon => true,

                SceneObjectType.Sun => true,

                SceneObjectType.Cloud => true,

                SceneObjectType.Flame => true,

                SceneObjectType.Lightning => true,

                SceneObjectType.MessageBubble => true,

                SceneObjectType.LocationPin => true,

                SceneObjectType.Particle => true,

                SceneObjectType.AbstractShape => true,

                _ => false
            };
        }

        public static Geometry Create(
            SceneObjectType type)
        {
            string data = type switch
            {
                SceneObjectType.Heart =>

                    "M 50,90 " +
                    "C 30,73 5,55 5,30 " +
                    "C 5,8 32,0 50,25 " +
                    "C 68,0 95,8 95,30 " +
                    "C 95,55 70,73 50,90 Z",

                SceneObjectType.Star =>

                    "M 50,0 " +
                    "Q 55,45 100,50 " +
                    "Q 55,55 50,100 " +
                    "Q 45,55 0,50 " +
                    "Q 45,45 50,0 Z",

                SceneObjectType.Moon =>

                    "M 72,5 " +
                    "C 15,-5 -5,55 22,82 " +
                    "C 50,110 85,92 96,65 " +
                    "C 48,85 20,30 72,5 Z",

                SceneObjectType.Cloud =>

                    "M 15,75 " +
                    "C -5,75 0,42 22,42 " +
                    "C 20,12 65,10 72,40 " +
                    "C 105,35 110,75 82,75 Z",

                SceneObjectType.Flame =>

                    "M 50,2 " +
                    "C 85,38 100,65 78,88 " +
                    "C 60,108 15,100 10,70 " +
                    "C 4,45 35,35 32,15 " +
                    "C 45,22 47,36 50,42 Z",

                SceneObjectType.Lightning =>

                    "M 55,3 L 15,58 L 45,58 " +
                    "L 35,97 L 88,35 L 57,35 Z",

                SceneObjectType.MessageBubble =>

                    "M 20,12 L 80,12 " +
                    "Q 95,12 95,27 " +
                    "L 95,65 Q 95,80 80,80 " +
                    "L 38,80 L 18,95 L 20,80 " +
                    "Q 5,80 5,65 L 5,27 " +
                    "Q 5,12 20,12 Z",

                SceneObjectType.LocationPin =>

                    "M 50,96 " +
                    "C 40,80 12,53 12,35 " +
                    "C 12,-7 88,-7 88,35 " +
                    "C 88,53 60,80 50,96 Z",

                SceneObjectType.Sun =>

                    "M 50,0 L 60,25 " +
                    "L 85,15 L 75,40 " +
                    "L 100,50 L 75,60 " +
                    "L 85,85 L 60,75 " +
                    "L 50,100 L 40,75 " +
                    "L 15,85 L 25,60 " +
                    "L 0,50 L 25,40 " +
                    "L 15,15 L 40,25 Z",

                SceneObjectType.AbstractShape =>

                    "M 50,5 " +
                    "C 90,0 105,45 85,75 " +
                    "C 65,105 15,100 5,55 " +
                    "C -5,25 20,10 50,5 Z",

                _ =>

                    "M 50,5 " +
                    "A 45,45 0 1 1 50,95 " +
                    "A 45,45 0 1 1 50,5 Z"
            };

            Geometry geometry =
                Geometry.Parse(data);

            if (geometry.CanFreeze)
                geometry.Freeze();

            return geometry;
        }
    }
}