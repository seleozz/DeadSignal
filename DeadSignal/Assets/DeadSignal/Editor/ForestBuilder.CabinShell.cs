using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSignal.Editor
{
    public sealed partial class ForestBuilder
    {
        private Material cabinGlass;

        private void BuildCabinRooms(Transform bedroom, Transform living, Transform porch, Material deck)
        {
            cabinGlass = CreateCabinGlass();

            void PlankFloor(Transform room, float minX, float maxX, float minZ, float maxZ, Material boards)
            {
                var floor = Block("Plank floor", new Vector3((minX + maxX) * 0.5f, FloorLift - 0.055f, (minZ + maxZ) * 0.5f),
                    new Vector3(maxX - minX, 0.11f, maxZ - minZ), boards, parent: room, collider: false);
                // Include the floor joists seen from below the house.
                AddBoxCollider(floor, new Vector3(0f, -0.175f, 0f), new Vector3(maxX - minX, 0.46f, maxZ - minZ));
            }

            void CeilingAndBeams(Transform room, float minX, float maxX, float minZ, float maxZ)
            {
                float span = maxX - minX, depth = maxZ - minZ;
                float middleZ = (minZ + maxZ) * 0.5f;
                Block("Board ceiling", new Vector3((minX + maxX) * 0.5f, Ceiling + 0.05f, middleZ),
                    new Vector3(span, 0.10f, depth), woodInner, parent: room);
                for (float x = minX + 0.14f; x < maxX; x += 0.95f)
                    Block("Ceiling joist", new Vector3(x, Ceiling - 0.065f, middleZ),
                        new Vector3(0.12f, 0.13f, depth), woodDark, parent: room, collider: false);
            }

            PlankFloor(living, BedroomMinX, LivingMaxX, BackWall, Partition, woodFloor);
            PlankFloor(bedroom, BedroomMinX, BedroomMaxX, Partition, FrontWall, woodFloor);
            CeilingAndBeams(living, BedroomMinX, LivingMaxX, BackWall, Partition);
            CeilingAndBeams(bedroom, BedroomMinX, BedroomMaxX, Partition, FrontWall);

            // Lengthwise distances and sill heights match the openings cut into the FBX.
            Rect Window(float min, float max, float sill = 3.08f) => Rect.MinMaxRect(min, sill, max, 4.29f);
            BuildCabinWall(bedroom, "Bedroom west wall", true, -4.05f, -4.45f, Partition, 4.45f,
                Window(1.94f, 2.56f));
            BuildCabinWall(bedroom, "Bedroom north wall", false, 4.08f, 4.45f, -4.45f, -0.34f,
                Window(-2.58f, -1.97f));
            BuildCabinWall(bedroom, "Entry wall", true, -0.66f, -0.34f, Partition, 4.45f,
                Rect.MinMaxRect(DoorMinZ, FloorLift, DoorMaxZ, 4.14f));
            BuildCabinWall(living, "Living west wall", true, -3.97f, -4.45f, -4.33f, Partition,
                Window(-2.44f, -1.87f));
            BuildCabinWall(living, "Living south wall", false, -3.93f, -4.34f, -4.45f, 3.23f,
                Window(-2.53f, -2f), Window(0.90f, 1.28f, 3.04f));
            BuildCabinWall(living, "Living east wall", true, 2.63f, 3.23f, -4.34f, -0.075f,
                Window(-2.44f, -1.88f));
            BuildCabinWall(living, "Porch-facing wall", false, -0.55f, -0.075f, -0.58f, 3.23f,
                Window(0.81f, 1.27f));

            void PartitionBlock(string name, float start, float end, float bottom)
            {
                Block(name, new Vector3((start + end) * 0.5f, (bottom + Ceiling) * 0.5f, -0.243f),
                    new Vector3(end - start, Ceiling - bottom, 0.55f), woodInner, parent: living, render: false);
            }
            PartitionBlock("Partition west", -4.12f, PassageMinX, FloorLift);
            PartitionBlock("Partition east", PassageMaxX, -0.57f, FloorLift);
            PartitionBlock("Passage header", PassageMinX, PassageMaxX, 4.12f);
            const float liningStart = -4.10f;
            var passage = new Rect(PassageMinX - liningStart, 0f, PassageMaxX - PassageMinX, 2.13f);
            Lining(bedroom, new Vector3(liningStart, FloorLift, 0.015f),
                new Vector3(BedroomMaxX, FloorLift, 0.015f), passage);
            Lining(living, new Vector3(liningStart, FloorLift, -0.50f),
                new Vector3(-0.57f, FloorLift, -0.50f), passage);

            foreach (float x in new[] { PassageMinX, PassageMaxX })
                Block("Passage jamb", new Vector3(x, 3.07f, -0.243f), new Vector3(0.11f, 2.13f, 0.65f),
                    woodDark, parent: living, collider: false);
            Block("Passage lintel", new Vector3((PassageMinX + PassageMaxX) * 0.5f, 4.14f, -0.243f),
                new Vector3(PassageMaxX - PassageMinX + 0.15f, 0.12f, 0.65f), woodDark, parent: living, collider: false);

            PlankFloor(porch, BedroomMaxX, 1.09f, -0.105f, 4.34f, deck);
            PlankFloor(porch, 1.09f, 2.81f, -0.105f, 1.65f, deck);
            PlankFloor(porch, 2.81f, 4.47f, -4.69f, 1.15f, deck);
            PlankFloor(porch, 0.73f, 2.81f, -4.69f, -4.19f, deck);
            BuildCabinSupports(porch);
            BuildCabinRailColliders(porch);
        }

        private void BuildCabinRailColliders(Transform porch)
        {
            Transform rails = Group("Porch railing collisions", porch);
            void Rail(string name, float x, float z, float width, float depth)
            {
                const float railHeight = 0.97f;
                AddBoxCollider(Group(name, rails).gameObject, new Vector3(x, FloorLift + railHeight * 0.5f, z),
                    new Vector3(width, railHeight, depth));
            }

            Rail("Side railing", 4.37f, -1.76f, 0.18f, 5.635f);
            Rail("Rear railing", 2.615f, -4.58f, 3.51f, 0.18f);
            // The neighboring span opposite the stairs is open.
            Rail("Outer front railing", 3.48f, 1.055f, 1.78f, 0.18f);
            Rail("Short landing railing", 0.315f, 4.195f, 1.36f, 0.18f);
        }

        private void BuildCabinWall(Transform room, string name, bool alongZ, float inside, float outside,
            float start, float end, params Rect[] openings)
        {
            Transform wall = Group(name, room);
            float outward = Mathf.Sign(outside - inside);
            float depth = Mathf.Abs(outside - inside);
            float center = (inside + outside) * 0.5f;
            Vector3 Point(float u, float y, float side) => alongZ ? new Vector3(side, y, u) : new Vector3(u, y, side);
            Vector3 Size(float width, float height, float thickness) => alongZ
                ? new Vector3(thickness, height, width)
                : new Vector3(width, height, thickness);

            void Panel(float left, float right, float bottom, float top)
            {
                if (right <= left || top <= bottom)
                    return;
                float u = (left + right) * 0.5f, y = (bottom + top) * 0.5f;
                Block("Solid wall", Point(u, y, center), Size(right - left, top - bottom, depth),
                    woodInner, parent: wall, render: false);
                GameObject planks = Block("Wall planks", Point(u, y, inside + outward * 0.048f), Size(right - left, top - bottom, 0.096f),
                    woodInner, parent: wall, collider: false);
                MeshFilter filter = planks.GetComponent<MeshFilter>();
                Mesh boards = Object.Instantiate(filter.sharedMesh);
                Vector3[] normals = boards.normals;
                Vector2[] uv = boards.uv;
                Vector2 offset = new Vector2(u, y) / 1.2f;
                for (int i = 0; i < uv.Length; ++i)
                    if (Mathf.Abs(alongZ ? normals[i].x : normals[i].z) > 0.9f)
                        uv[i] += offset;
                boards.uv = uv;
                filter.sharedMesh = boards;
                if (Mathf.Approximately(bottom, FloorLift))
                    Block("Skirting", Point(u, bottom + 0.061f, inside - outward * 0.012f),
                        Size(right - left, 0.122f, 0.049f), woodDark, parent: wall, collider: false);
            }

            float cursor = start;
            foreach (Rect opening in openings)
            {
                Panel(cursor, opening.xMin, FloorLift, Ceiling);
                Panel(opening.xMin, opening.xMax, FloorLift, opening.yMin);
                Panel(opening.xMin, opening.xMax, opening.yMax, Ceiling);
                cursor = opening.xMax;
                if (opening.yMin <= FloorLift)
                    continue; // The entry already has its own moving door and frame.

                Transform window = Group("Glazed window", wall);
                float trim = 0.075f;
                foreach (float u in new[] { opening.xMin, opening.xMax })
                    Block("Window jamb", Point(u, opening.center.y, center),
                        Size(trim, opening.height + 0.09f, depth + 0.07f), woodDark, parent: window, collider: false);
                Block("Window head", Point(opening.center.x, opening.yMax, center),
                    Size(opening.width + trim, trim, depth + 0.07f), woodDark, parent: window, collider: false);
                Block("Window sill", Point(opening.center.x, opening.yMin, center),
                    Size(opening.width + 0.12f, 0.09f, depth + 0.13f), woodDark, parent: window, collider: false);
                float sash = Mathf.Lerp(inside, outside, 0.64f);
                Block("Window crossbar", Point(opening.center.x, opening.center.y + 0.08f, sash),
                    Size(opening.width, 0.043f, 0.049f), woodDark, parent: window, collider: false);
                GameObject glass = Block("Glass", Point(opening.center.x, opening.center.y, sash),
                    Size(opening.width, opening.height, 0.009f), cabinGlass, parent: window, collider: false);
                AddBoxCollider(glass, Vector3.zero, Size(opening.width + 0.04f, opening.height + 0.04f, 0.064f));
                glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Panel(cursor, end, FloorLift, Ceiling);
        }

        private void BuildCabinSupports(Transform porch)
        {
            Transform supports = Group("Stilts and stair structure", porch);
            void Post(float x, float z, float top)
            {
                const float bottom = -0.08f;
                Block("Post collision", new Vector3(x, (top + bottom) * 0.5f, z),
                    new Vector3(0.236f, top - bottom, 0.236f), woodDark, parent: supports, render: false);
            }

            foreach (float z in new[] { -4.16f, -2.245f, -0.077f, 2.125f, 4.195f })
                Post(-4.187f, z, 1.65f);
            foreach (float z in new[] { -4.16f, -0.077f, 4.195f })
                Post(-2.29f, z, 1.65f);
            foreach (float z in new[] { -4.16f, -0.077f, 2.125f, 4.195f })
                Post(-0.56f, z, 1.65f);
            Post(2.59f, -0.75f, 1.65f);
            foreach (float x in new[] { 0.858f, 2.59f, 4.37f })
            foreach (float z in new[] { -4.58f, 1.055f })
                Post(x, z, 4.66f);
            Post(4.37f, -2.35f, 4.66f);
            Post(4.37f, -0.75f, 4.66f);
            Post(0.995f, 4.195f, 4.66f);

            Vector3 foot = new Vector3(1.94f, 0.04f, 4.84f);
            Vector3 top = new Vector3(1.94f, FloorLift, 1.61f);
            Quaternion slope = Quaternion.FromToRotation(Vector3.forward, (foot - top).normalized);
            float length = Vector3.Distance(foot, top);
            Vector3 midpoint = (foot + top) * 0.5f;
            var ramp = Block("Stair collision", midpoint - slope * Vector3.up * 0.07f,
                new Vector3(1.65f, 0.14f, length), woodDark, parent: supports, render: false);
            ramp.transform.localRotation = slope;
            foreach (float edge in new[] { -0.69f, 0.69f })
            {
                var stringer = Block("Stair stringer collision", midpoint + Vector3.right * edge - slope * Vector3.up * 0.23f,
                    new Vector3(0.14f, 0.31f, length), woodDark, parent: supports, render: false);
                stringer.transform.localRotation = slope;
            }
            Post(1.31f, 2.08f, 1.70f);
            Post(2.54f, 2.08f, 1.70f);
        }

        private static Material CreateCabinGlass()
        {
            Material glass = CabinLitMaterial("StiltHouseGlass");
            glass.CopyPropertiesFromMaterial(Load<Material>(GeneratedPath + "/Materials/CabinWindowGlass.mat"));
            glass.SetColor("_BaseColor", new Color(0.28f, 0.35f, 0.40f, 0.12f));
            glass.SetColor("_EmissionColor", Color.black);
            glass.DisableKeyword("_EMISSION");
            glass.SetFloat("_Smoothness", 0.68f);
            glass.SetFloat("_SpecularHighlights", 0f);
            glass.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            glass.SetFloat("_SrcBlend", (float)BlendMode.One);
            EditorUtility.SetDirty(glass);
            return glass;
        }
    }
}
