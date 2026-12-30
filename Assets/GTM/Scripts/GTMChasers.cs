using UnityEngine;
using UnityEngine.AI;

namespace GTM
{
    // Decides who hunts you in the house, from the choice on the start screen (Granny, Grandpa or both).
    // Granny is the game's own and stays as it was. Grandpa is added next to her, and when only he is chosen
    // Granny is switched off and kept off.
    public class GTMChasers : MonoBehaviour
    {
        // how long after the game has started he stays away, so that the wake up and the first steps are quiet
        const float FirstDelay = 25f;
        const float MinSpawnDistance = 16f;

        GTMGrandpa grandpa;
        EnemyAIGranny[] grannies;
        float playingSince = -1f;
        float nextGrannyCheck;
        bool gaveUp;

        public static GTMChasers Create(string scene)
        {
            // the forest and the end cut scene have no house to hunt in
            if (scene != "Scene")
            {
                return null;
            }
            GameObject go = new GameObject("GTM Chasers");
            return go.AddComponent<GTMChasers>();
        }

        void Update()
        {
            int mode = GTMSettings.Chasers;
            if (mode == GTMSettings.OnlyGrandpa)
            {
                KeepGrannyAway();
            }
            if (mode == GTMSettings.OnlyGranny || gaveUp || grandpa != null)
            {
                return;
            }

            GTMRig rig = GTMRig.Current;
            if (rig == null || !rig.Playing)
            {
                return;
            }
            if (playingSince < 0f)
            {
                playingSince = Time.time;
            }
            if (Time.time - playingSince < FirstDelay)
            {
                return;
            }
            Spawn(rig);
        }

        void Spawn(GTMRig rig)
        {
            Vector3 at;
            if (!FindSpawnPoint(rig.HeadPosition, out at))
            {
                Debug.LogWarning("GTM: found no place on the nav mesh to put Grandpa");
                gaveUp = true;
                return;
            }
            GameObject go = new GameObject("GTM Grandpa");
            go.transform.position = at;
            grandpa = go.AddComponent<GTMGrandpa>();
            grandpa.Setup(FindGranny());
            Debug.Log("GTM: Grandpa starts at " + at);
        }

        // somewhere walkable, a good way from the player and connected to where the player is
        static bool FindSpawnPoint(Vector3 player, out Vector3 point)
        {
            point = Vector3.zero;
            NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
            if (mesh.vertices == null || mesh.vertices.Length == 0)
            {
                return false;
            }
            NavMeshHit onMesh;
            bool playerOnMesh = NavMesh.SamplePosition(player, out onMesh, 5f, NavMesh.AllAreas);
            NavMeshPath path = new NavMeshPath();

            for (int i = 0; i < 80; i++)
            {
                Vector3 v = mesh.vertices[Random.Range(0, mesh.vertices.Length)];
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(v, out hit, 1.5f, NavMesh.AllAreas))
                {
                    continue;
                }
                float away = Vector3.Distance(hit.position, player);
                if (away < MinSpawnDistance || away > 80f)
                {
                    continue;
                }
                if (playerOnMesh)
                {
                    if (!NavMesh.CalculatePath(hit.position, onMesh.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                    {
                        continue;
                    }
                }
                point = hit.position;
                return true;
            }
            return false;
        }

        EnemyAIGranny FindGranny()
        {
            if (grannies == null || grannies.Length == 0)
            {
                grannies = Resources.FindObjectsOfTypeAll<EnemyAIGranny>();
            }
            for (int i = 0; i < grannies.Length; i++)
            {
                if (grannies[i] != null && grannies[i].gameObject.scene.IsValid())
                {
                    return grannies[i];
                }
            }
            return null;
        }

        // the game switches her on at the start of a night and at other moments; check now and then
        void KeepGrannyAway()
        {
            if (Time.time < nextGrannyCheck)
            {
                return;
            }
            nextGrannyCheck = Time.time + 0.5f;
            EnemyAIGranny g = FindGranny();
            if (g != null && g.gameObject.activeSelf)
            {
                g.gameObject.SetActive(false);
            }
        }
    }
}
