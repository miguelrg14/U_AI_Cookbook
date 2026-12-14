// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Keeps a number of copies of one agent alive in an area: it fills the area at the start and, when an agent
    ///     is killed (destroyed or deactivated), spawns a new one at a free random spot after a delay.
    /// </summary>
    public class AgentPopulation
    {
        public int Target;
        public float RespawnDelay = 3f;

        readonly GameObject template;
        readonly Bounds area;
        readonly float height;
        readonly Transform parent;
        readonly List<GameObject> members = new List<GameObject>();
        readonly List<GameObject> alive = new List<GameObject>();
        float timer;

        /// <param name="source">Agent already in the scene: it counts as the first member and is copied for the rest</param>
        public AgentPopulation(GameObject source, int target, Bounds area)
        {
            Target = target;
            this.area = area;
            height = source.transform.position.y;
            parent = source.transform.parent;

            // Inactive copy kept aside, so new agents start from the same state even after the source dies.
            // The source is switched off while copying so the copy is born inactive and none of its scripts start.
            bool wasActive = source.activeSelf;
            source.SetActive(false);
            template = Object.Instantiate(source, parent);
            template.name = source.name;
            source.SetActive(wasActive);

            members.Add(source);
            while (members.Count < target) Spawn();
        }

        /// <summary> Members still alive (active in the scene) </summary>
        public IReadOnlyList<GameObject> Alive
        {
            get
            {
                alive.Clear();
                foreach (var member in members)
                    if (member != null && member.activeInHierarchy) alive.Add(member);
                return alive;
            }
        }

        public void Tick(float deltaTime)
        {
            members.RemoveAll(m => m == null);
            if (Alive.Count >= Target)
            {
                timer = 0f;
                return;
            }
            timer += deltaTime;
            if (timer < RespawnDelay) return;
            timer = 0f;

            // Reuse a deactivated body if there is one, so the scene doesn't fill with dead copies
            var dead = members.Find(m => !m.activeSelf);
            if (dead != null)
            {
                members.Remove(dead);
                Object.Destroy(dead);
            }
            Spawn();
        }

        GameObject Spawn()
        {
            var agent = Object.Instantiate(template, RandomPoint(), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), parent);
            agent.name = template.name;
            agent.SetActive(true);
            members.Add(agent);
            return agent;
        }

        /// <summary> Random spot in the area with nothing solid around it </summary>
        Vector3 RandomPoint()
        {
            Vector3 point = area.center;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                point = new Vector3(Random.Range(area.min.x, area.max.x), height, Random.Range(area.min.z, area.max.z));
                // Checked above the floor, so only walls, obstacles and other agents count
                if (!Physics.CheckSphere(point + Vector3.up * 1.5f, 1.1f, ~0, QueryTriggerInteraction.Ignore)) break;
            }
            return point;
        }

        /// <summary> Floor of the scene (a renderer named <paramref name="floorName"/>), shrunk away from the walls </summary>
        public static Bounds FloorArea(string floorName = "Plane", float margin = 3f)
        {
            var floor = GameObject.Find(floorName);
            var renderer = floor != null ? floor.GetComponent<Renderer>() : null;
            if (renderer == null) return new Bounds(Vector3.zero, new Vector3(30f, 0f, 30f));
            var bounds = renderer.bounds;
            bounds.Expand(new Vector3(-margin * 2f, 0f, -margin * 2f));
            return bounds;
        }
    }
}
