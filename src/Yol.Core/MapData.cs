using System;

namespace Yol.Core
{
    // The whole game map as written by MapBuilder and read by the game.
    // Public fields only, no dictionaries, no nested arrays: this is what
    // UnityEngine.JsonUtility can read, and System.Text.Json can write.
    //
    // Coordinates are local metres around (lat0, lon0): +X east, +Z SOUTH.
    // The Unity side flips Z (see YolSpace) so that +Z is north there.
    [Serializable]
    public class MapData
    {
        public int version = 1;
        public string name = "";
        public double lat0;
        public double lon0;
        public float halfSize;

        // Height field of the playable square. Row 0 is the NORTH edge, column 0 the WEST edge.
        // heightsB64 = base64 of gridN*gridN little-endian ushort; h = minH + v/65535*(maxH-minH).
        public int gridN;
        public float minH;
        public float maxH;
        public string heightsB64 = "";

        // Coarse backdrop (surrounding mountains), same encoding.
        public float backHalfSize;
        public int backN;
        public float backMinH;
        public float backMaxH;
        public string backHeightsB64 = "";

        public RoadData[] roads = new RoadData[0];
        public BuildingData[] buildings = new BuildingData[0];
        public PlaceData[] places = new PlaceData[0];
        public AreaData[] areas = new AreaData[0];

        // Trees: 4 floats each — x, z, kind (0 poplar, 1 fruit tree), height in metres.
        // Positions are GENERATED from satellite greenness; they are not surveyed trees.
        public float[] trees = new float[0];

        // Where the player begins (beside the owner's home), if the map says so.
        public bool hasStart;
        public float startX, startZ, startHeading;

        public string[] credits = new string[0];
        public MapStats stats = new MapStats();
    }

    [Serializable]
    public class MapStats
    {
        public int osmRoads;
        public float osmRoadKm;
        public int osmBuildings;       // real footprints from OpenStreetMap
        public int osmAmenities;       // school / place_of_worship / shop found in OpenStreetMap
        public int manualPlaces;       // from data/places.json
        public int generatedBuildings; // always 0: houses are never invented
        public int generatedTrees;
        public int tracedBuildings;    // outlines read off the owner's map pictures
    }

    [Serializable]
    public class RoadData
    {
        public long id;
        public string kind = "";    // OSM highway value
        public string name = "";
        public string surface = ""; // asphalt | gravel | dirt (game surface, see MapBuilder)
        public float width;
        public float[] xz = new float[0];
    }

    [Serializable]
    public class BuildingData
    {
        public long id;
        public string kind = "";    // house | school | mosque | shop
        public string name = "";
        public string source = "";  // "osm", or "traced" from the owner's map pictures
        public string roof = "";    // traced only: roof colour seen from above (b, w, r, d, t)
        public float height;
        public float[] xz = new float[0]; // footprint ring, not closed
    }

    // A landmark known only as a point (OSM node or data/places.json).
    // Its position is real; the 3D model standing there is generic.
    [Serializable]
    public class PlaceData
    {
        public string kind = "";    // school | mosque | shop
        public string name = "";
        public string source = "";  // "osm" | "manual"
        public float x;
        public float z;
    }

    [Serializable]
    public class AreaData
    {
        public long id;
        public string kind = "";    // farmland | residential | military | aerodrome ...
        public string name = "";
        public float[] xz = new float[0];
    }
}
