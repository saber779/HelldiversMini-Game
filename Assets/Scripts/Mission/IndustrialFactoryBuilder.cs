using UnityEngine;

namespace MiniHelldivers
{
    internal static class IndustrialFactoryBuilder
    {
        private static Material smokeMaterial;

        internal static Transform Build(Transform parent, Vector3 position, float yaw, int ordinal)
        {
            Transform factory = new GameObject("Automaton Industrial Factory").transform;
            factory.SetParent(parent, false);
            factory.position = position;
            factory.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (ObjectiveLandmarkArt.Build(factory, "IndustrialFactory"))
            {
                BuildDetailedGameplayParts(factory);
                return factory;
            }
            Material steel = RuntimeAssets.GetMaterial("factory_steel", new Color(0.27f, 0.3f, 0.32f), 0.55f, 0.25f);
            Material dark = RuntimeAssets.GetMaterial("factory_dark", new Color(0.09f, 0.11f, 0.12f), 0.6f, 0.3f);
            Material concrete = RuntimeAssets.GetMaterial("factory_foundation", new Color(0.34f, 0.34f, 0.32f), 0.05f, 0.1f);
            Material warning = RuntimeAssets.GetMaterial("factory_warning", new Color(0.8f, 0.52f, 0.12f), 0.1f, 0.2f);
            Material furnace = RuntimeAssets.GetMaterial("factory_furnace", new Color(1f, 0.19f, 0.035f), 0f, 0.3f, 2.1f);
            Block("Reinforced Factory Foundation", factory, new Vector3(0f, -0.55f, 0f), new Vector3(16f, 1.4f, 12f), concrete, true);
            Block("Factory Main Hall", factory, new Vector3(0f, 3.65f, 0f), new Vector3(14f, 7f, 10f), steel, true);
            Block("Raised Factory Roof", factory, new Vector3(0f, 7.5f, 0f), new Vector3(15.3f, 0.8f, 11.1f), dark, true);
            Block("Loading Bay", factory, new Vector3(0f, 2.8f, 5.03f), new Vector3(4.6f, 3.8f, 0.1f), dark);
            Block("Furnace Glow", factory, new Vector3(-4.5f, 3.5f, 5.08f), new Vector3(2.2f, 1.1f, 0.13f), furnace);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int bay = 0; bay < 4; bay++)
                {
                    Block("Factory Steel Rib", factory, new Vector3(side * 7.05f, 4.5f, -3.8f + bay * 2.5f),
                        new Vector3(0.24f, 7.6f, 0.24f), dark);
                    Block("Factory Vent", factory, new Vector3(side * 7.18f, 5.4f, -3.8f + bay * 2.5f),
                        new Vector3(0.18f, 0.7f, 1.6f), warning);
                }
                Chimney(factory, new Vector3(side * 4.6f, 7.3f, -2.8f), 9f + ordinal * 1.4f,
                    1.25f, steel, warning);
                RuntimeAssets.Primitive("Factory Pressure Tank", PrimitiveType.Cylinder, factory,
                    new Vector3(side * 9.2f, 3.3f, -2f), new Vector3(2.6f, 3.2f, 2.6f), steel, true);
                RuntimeAssets.Primitive("Roof Exhaust Pipe", PrimitiveType.Cylinder, factory,
                    new Vector3(side * 3.3f, 8.2f, 2f), new Vector3(0.42f, 2.4f, 0.42f), dark)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            for (int window = 0; window < 5; window++)
            {
                Vector3 windowPosition = new Vector3(-5.5f + window * 2.75f, 6f, 5.08f);
                Block("Factory Window Frame", factory, windowPosition, new Vector3(1.7f, 0.85f, 0.12f), dark);
                Block("Factory Interior Window", factory, windowPosition + Vector3.forward * 0.07f,
                    new Vector3(1.4f, 0.6f, 0.05f), furnace);
            }
            for (int side = -1; side <= 1; side += 2)
                Block("Assembly Exit Door Frame", factory, new Vector3(side * 2.4f, 2.7f, 5.18f),
                    new Vector3(0.25f, 4.1f, 0.22f), warning);
            Block("Assembly Conveyor", factory, new Vector3(0f, 0.18f, 5.9f),
                new Vector3(3.8f, 0.3f, 1.5f), dark);
            for (int roller = 0; roller < 6; roller++)
                RuntimeAssets.Primitive("Assembly Conveyor Roller", PrimitiveType.Cylinder, factory,
                    new Vector3(0f, 0.37f, 5.3f + roller * 0.24f), new Vector3(0.12f, 1.8f, 0.12f), steel)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            for (int stripe = 0; stripe < 8; stripe++)
                Block("Loading Bay Hazard Marking", factory, new Vector3(-2.1f + stripe * 0.6f, 1.05f, 5.13f),
                    new Vector3(0.31f, 0.18f, 0.06f), warning);
            return factory;
        }

        private static void BuildDetailedGameplayParts(Transform factory)
        {
            Material dark = RuntimeAssets.GetMaterial("factory_dark", new Color(.09f, .11f, .12f), .6f, .3f);
            Material furnace = RuntimeAssets.GetMaterial("factory_furnace", new Color(1f, .19f, .035f), 0f, .3f, 2.1f);
            // Exact legacy hull dimensions retain blast targeting and the exit corridor.
            HiddenHull("Reinforced Factory Foundation", factory, new Vector3(0f, -.55f, 0f), new Vector3(16f, 1.4f, 12f), dark);
            HiddenHull("Factory Main Hall", factory, new Vector3(0f, 3.65f, 0f), new Vector3(14f, 7f, 10f), dark);
            HiddenHull("Raised Factory Roof", factory, new Vector3(0f, 7.5f, 0f), new Vector3(15.3f, .8f, 11.1f), dark);
            HiddenHull("Factory Clerestory", factory, new Vector3(0f, 7.8f, -.15f), new Vector3(5.8f, 1.45f, 10.5f), dark);
            Block("Furnace Glow", factory, new Vector3(-4.55f, 3.6f, 5.10f), new Vector3(1.92f, 1.02f, .035f), furnace);
            Block("Secondary Furnace Glow", factory, new Vector3(4.55f, 3.6f, 5.10f), new Vector3(1.92f, 1.02f, .035f), furnace);
            for (int side = -1; side <= 1; side += 2)
            {
                HiddenHull("Factory Service Catwalk", factory, new Vector3(side * 7.75f, 3.4f, 0f), new Vector3(1.45f, .16f, 8.7f), dark);
                for (int step = 0; step < 3; step++)
                    HiddenHull("Factory Ground Step", factory, new Vector3(side * 8f, .16f + step * .26f, -3.8f + step), new Vector3(1f, .23f, .54f), dark);
                GameObject tank = RuntimeAssets.Primitive("Factory Pressure Tank", PrimitiveType.Cylinder, factory,
                    new Vector3(side * 9.2f, 3.3f, -2f), new Vector3(2.6f, 3.2f, 2.6f), dark, true);
                tank.GetComponent<Renderer>().enabled = false;
                GameObject chimney = RuntimeAssets.Primitive("Factory Chimney", PrimitiveType.Cylinder, factory,
                    new Vector3(side * 4.65f, 13.85f, -2.85f), new Vector3(1.2f, 6.75f, 1.2f), dark, true);
                chimney.GetComponent<Renderer>().enabled = false;
                AddSmoke(factory, new Vector3(side * 4.65f, 20.7f, -2.85f), 1.1f);
            }
        }

        private static void HiddenHull(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject hull = RuntimeAssets.Primitive(name, PrimitiveType.Cube, parent, position, size, material, true);
            hull.GetComponent<Renderer>().enabled = false;
        }

        internal static void Chimney(Transform parent, Vector3 basePosition, float height,
            float diameter, Material steel, Material marking)
        {
            RuntimeAssets.Primitive("Factory Chimney", PrimitiveType.Cylinder, parent,
                basePosition + Vector3.up * height * 0.5f, new Vector3(diameter, height * 0.5f, diameter), steel, true);
            for (int ring = 1; ring <= 3; ring++)
                RuntimeAssets.Primitive("Chimney Reinforcement Ring", PrimitiveType.Cylinder, parent,
                    basePosition + Vector3.up * height * ring / 4f,
                    new Vector3(diameter * 1.08f, 0.085f, diameter * 1.08f), marking);
            RuntimeAssets.Primitive("Chimney Exhaust Rim", PrimitiveType.Cylinder, parent,
                basePosition + Vector3.up * height, new Vector3(diameter * 1.18f, 0.14f, diameter * 1.18f), marking);
            AddSmoke(parent, basePosition + Vector3.up * (height + 0.18f), diameter);
        }

        private static void Block(string name, Transform parent, Vector3 position, Vector3 size,
            Material material, bool collider = false)
        {
            GameObject block = RuntimeAssets.Primitive(name, PrimitiveType.Cube, parent, position, size, material, collider);
            block.GetComponent<MeshFilter>().sharedMesh = EnemyModelBuilder.ArmorPlate;
        }

        private static void AddSmoke(Transform parent, Vector3 origin, float diameter)
        {
            if (smokeMaterial == null)
            {
                smokeMaterial = new Material(Shader.Find("MiniHelldivers/IndustrialSmoke"));
                smokeMaterial.name = "Factory Exhaust Smoke";
            }
            GameObject source = new GameObject("Factory Chimney Smoke");
            source.transform.SetParent(parent, false);
            source.transform.localPosition = origin;
            source.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem particles = source.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(diameter * 0.8f, diameter * 1.4f);
            main.startColor = new Color(0.2f, 0.22f, 0.24f, 0.46f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;
            var emission = particles.emission;
            emission.rateOverTime = 5f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = diameter * 0.3f;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0.55f;
            velocity.y = 0.45f;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 4f));
            var alpha = particles.colorOverLifetime;
            alpha.enabled = true;
            Gradient color = new Gradient();
            color.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.12f), new GradientAlphaKey(0f, 1f) });
            alpha.color = color;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;
            particles.Play();
        }
    }
}
