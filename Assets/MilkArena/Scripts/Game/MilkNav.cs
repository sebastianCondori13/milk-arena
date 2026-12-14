using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MilkArena
{
    /// <summary>
    /// Malla de navegación para los bots, hecha al vuelo con los colliders del mapa cargado.
    /// Solo la usa el anfitrión (los bots corren en el servidor).
    /// </summary>
    public static class MilkNav
    {
        static MapInfo builtFor;
        static NavMeshDataInstance instance;

        public static void Ensure()
        {
            var map = MapInfo.I;
            if (map == null || map == builtFor) return;
            builtFor = map;
            if (instance.valid) instance.Remove();

            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.42f;
            settings.agentHeight = 1.3f;
            settings.agentClimb = 0.55f;
            settings.agentSlope = 46f;
            settings.minRegionArea = 1.5f;

            var bounds = new Bounds(map.center, new Vector3(240f, 100f, 240f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, MilkLayers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data != null) instance = NavMesh.AddNavMeshData(data);
            Debug.Log("[BOTS] malla de navegación lista con " + sources.Count + " piezas");
        }

        /// <summary>Calcula el camino; devuelve cuántas esquinas quedaron en <paramref name="corners"/>.</summary>
        public static int Path(Vector3 from, Vector3 to, NavMeshPath path, Vector3[] corners)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 3f, NavMesh.AllAreas)) return 0;
            if (!NavMesh.SamplePosition(to, out NavMeshHit b, 6f, NavMesh.AllAreas)) return 0;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) return 0;
            if (path.status == NavMeshPathStatus.PathInvalid) return 0;
            return path.GetCornersNonAlloc(corners);
        }
    }
}
