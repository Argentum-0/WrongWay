using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace WrongWay
{
    internal sealed partial class CrewVisuals
    {
        private readonly StageWeather weather;
        private readonly Transform root;
        private readonly DriverCockpit cockpit;
        private readonly Transform partnerHead;
        private readonly Quaternion neutralHead;
        private Quaternion animatedHead;
        private SeatPhysics crash;
        private int simulatedHit;
        private readonly bool navigatorView;
        private Vector2? partnerLook;
        private readonly Transform tablet;
        private readonly Paw[] driver = new Paw[2];
        private readonly Paw[] navigatorPaws = new Paw[2];

        private readonly System.Collections.Generic.List<Object> generated = new();

        public CrewVisuals(RaceSession race, bool navigator)
        {
            cockpit = race.car.GetComponentInChildren<DriverCockpit>();
            root = race.car.transform;
            navigatorView = navigator;
            var driverHead = Seat("Mole", -.38f, navigator, driver, .345f);
            var navigatorHead = Seat("Beaver", .43f, !navigator, navigatorPaws, .30f);
            partnerHead = navigator ? driverHead : navigatorHead;
            animatedHead = neutralHead = partnerHead.localRotation;
            tablet = new GameObject("Route sheet").transform;
            tablet.SetParent(root, false);
            BuildCabin(cockpit.transform, race);
            BuildRoute(race.path);
            BuildWindshield();
            weather = new StageWeather(race);
        }

        public void SetPartnerLook(Vector2 angles)
        {
            partnerLook = new Vector2(Mathf.Clamp(angles.x, -32, 56), Mathf.Clamp(angles.y, -100, 100));
        }

        private Material Fur(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            var paint = Material(color);
            paint.SetFloat("_Smoothness", .2f);
            return paint;
        }

        private Transform Seat(string animal, float x, bool showHead, Paw[] paws, float segmentLength)
        {
            var model = Object.Instantiate(Resources.Load<GameObject>(animal), root, false);
            model.transform.localPosition = new Vector3(x, 1.46f, -.53f);
            // The camera is inside the local character's head.
            bodies.Add(model.transform);
            var head = model.transform.Find("Head");
            head.gameObject.SetActive(showHead);
            var colors = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = mesh.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var name = slots[i].name;
                    if (!name.StartsWith("Fur_") || name.Length < 10) continue;
                    if (!colors.TryGetValue(name, out var paint))
                        colors[name] = paint = Fur("#" + name.Substring(4, 6));
                    slots[i] = paint;
                }
                mesh.sharedMaterials = slots;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Both exported bodies use coat and belly as their first two slots.
            var body = model.transform.Find("Body").GetComponent<MeshRenderer>().sharedMaterials;
            for (int i = 0; i < paws.Length; i++)
                paws[i] = new Paw(root, x, i == 0 ? -1 : 1, segmentLength, body[0], body[1]);
            return head;
        }

        private sealed class Paw
        {
            private readonly Transform upper, forearm, hand;
            public Vector3 Shoulder { get; private set; }
            public Vector3 Elbow { get; private set; }
            public Transform Hand => hand;
            private readonly Vector3 shoulder;
            private readonly float side;
            private readonly float segmentLength;

            public Paw(Transform parent, float seat, float side, float segmentLength, Material fur, Material pad)
            {
                this.side = side;
                this.segmentLength = segmentLength;
                shoulder = new Vector3(seat + side * .184f, 1.104f, -.51f);
                upper = Part("Upper arm", parent, PrimitiveType.Capsule, shoulder, Vector3.one, fur);
                forearm = Part("Forearm", parent, PrimitiveType.Capsule, shoulder, Vector3.one, fur);
                hand = Part("Paw", parent, PrimitiveType.Sphere, shoulder, new(.114f,.15f,.12f), pad);
                Part("Thumb", hand, PrimitiveType.Sphere, new(-side*.36f,.15f,-.21f),
                    new(.54f,.50f,.56f), pad);
            }

            public void Reach(Vector3 grip, Quaternion rotation, Transform torso, float seatX)
            {
                // Fold the elbow down and out as the grip approaches the shoulder.
                var joint = torso.localPosition + torso.localRotation * (shoulder - new Vector3(seatX,1.46f,-.53f));
                var reach = grip - joint;
                var bend = Vector3.ProjectOnPlane(new Vector3(side * .75f, -1, 0), reach).normalized;
                float offset = Mathf.Sqrt(Mathf.Max(0, segmentLength * segmentLength - reach.sqrMagnitude * .25f));
                var elbow = joint + reach*.5f + bend*offset;
                Pose(joint, elbow, grip, rotation);
            }

            public void Pose(Vector3 joint, Vector3 elbow, Vector3 grip, Quaternion rotation)
            {
                Shoulder = joint;
                Elbow = elbow;
                Segment(upper, joint, elbow, .134f);
                Segment(forearm, elbow, grip, .112f);
                hand.localPosition = grip;
                hand.localRotation = rotation;
            }

            private static void Segment(Transform segment, Vector3 start, Vector3 end, float width)
            {
                var axis = end - start;
                segment.localPosition = (start + end)*.5f;
                segment.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
                segment.localScale = new Vector3(width, (axis.magnitude + width)*.5f, width);
            }
        }

        public void Update(RaceSession race)
        {
            float movement = Mathf.Sin(Time.time * 2.4f);
            UpdateStage(race, movement);

            float turn = cockpit.car.Steering;
            var angles = partnerLook ?? (navigatorView ? new Vector2(0, turn * 14) : new Vector2(16 + movement, 0));
            var gaze = Quaternion.Euler(angles.x, angles.y, -turn * 3);
            animatedHead = Quaternion.Slerp(animatedHead, gaze * neutralHead, 1 - Mathf.Exp(-18 * Time.deltaTime));
            partnerHead.localRotation = animatedHead;

            var wheel = cockpit.steeringWheel;
            // Slide the paws around the circular rim before the driver's arms cross.
            float steering = cockpit.WheelAngle;
            var slide = Quaternion.AngleAxis(Mathf.Clamp(steering, -62, 62) - steering, Vector3.forward);
            var gripRotation = Quaternion.Inverse(root.rotation) * wheel.rotation * slide;
            for(int i=0;i<2;i++)
            {
                float side = i == 0 ? -1 : 1;
                var point = wheel.TransformPoint(slide * new Vector3(side*.218f,.026f,-.025f));
                driver[i].Reach(root.InverseTransformPoint(point), gripRotation, bodies[0], -.38f);
                var edge = tablet.TransformPoint(new Vector3(.26f*side,-.085f,-.022f));
                var hand = Vector3.Lerp(root.InverseTransformPoint(edge),
                    new Vector3(.43f + side * .175f, .91f, -.26f), drop);
                navigatorPaws[i].Reach(hand, tablet.localRotation, bodies[1], .43f);
            }

            float age = race.State == RaceState.Won || race.State == RaceState.Lost
                ? SeatPhysics.Duration : race.Elapsed - race.LastImpact;
            if (race.DropId != simulatedHit)
            {
                simulatedHit = race.DropId;
                crash?.Dispose();
                crash = age < SeatPhysics.Duration ? new SeatPhysics(this, race.Recoil) : null;
            }
            if (crash == null) return;
            if (age >= SeatPhysics.Duration)
            {
                crash.Dispose();
                crash = null;
            }
            else
            {
                crash.Apply(age);
                // PhysX separates the simulated limbs, but blending back to the
                // map pose can cross the driver's elbow between simulation steps.
                float edge = float.NegativeInfinity;
                foreach (var arm in driver)
                {
                    edge = Mathf.Max(edge, Mathf.Max(arm.Shoulder.x, arm.Elbow.x) + .067f);
                    edge = Mathf.Max(edge, arm.Hand.localPosition.x + .086f);
                }
                foreach (var arm in navigatorPaws)
                {
                    var elbow = arm.Elbow;
                    var glove = arm.Hand.localPosition;
                    elbow.x = Mathf.Max(elbow.x, edge + .07f);
                    glove.x = Mathf.Max(glove.x, edge + .09f);
                    arm.Pose(arm.Shoulder, elbow, glove, arm.Hand.localRotation);
                }
            }
        }

        public void Dispose()
        {
            crash?.Dispose();
            weather.Dispose();
            foreach (var resource in generated) Object.Destroy(resource);
        }

        private Material Material(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color=color };
            generated.Add(material);
            return material;
        }

        private static Transform Part(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var part=GameObject.CreatePrimitive(type);
            part.name=name;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=scale;
            part.GetComponent<Collider>().enabled=false;
            var renderer=part.GetComponent<Renderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return part.transform;
        }
    }
}
