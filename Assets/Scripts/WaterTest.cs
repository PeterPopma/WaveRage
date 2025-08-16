using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

public class WaterTest : MonoBehaviour
{
    public Transform[] floatPoints;
    public WaterSurface waterSurface;

    WaterSearchParameters searchParams = new WaterSearchParameters();
    WaterSearchResult searchResult = new WaterSearchResult();

    void FixedUpdate()
    {
        foreach (Transform point in floatPoints)
        {
            float waterHeight = SampleWaterHeight(point.position);
            point.transform.position = new Vector3(point.transform.position.x,
                waterHeight,
                point.transform.position.z);
        }
    }

    float SampleWaterHeight(Vector3 worldPos)
    {
        searchParams.startPositionWS = searchResult.projectedPositionWS;
        searchParams.targetPositionWS = worldPos;
        searchParams.error = 0.01f;
        searchParams.maxIterations = 8;

        if (waterSurface.ProjectPointOnWaterSurface(searchParams, out searchResult))
            return searchResult.projectedPositionWS.y;

        return waterSurface.transform.position.y; // fallback
    }
}
