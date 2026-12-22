using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WrongWay
{
    internal sealed partial class CrewVisuals
    {
        // PhysX works in cabin coordinates. The seat and wheel are stationary in
        // this scene, so joint corrections cannot steer or accelerate the real car.
        private sealed class SeatPhysics : System.IDisposable
        {
            public const float Duration = .94f;
            const float Step = 1f / 120;
            readonly Scene scene;
            readonly PhysicsScene world;
            readonly List<Collider> links = new(16);
            readonly Occupant[] occupants = new Occupant[2];
            int ticks, firstOwnLink;

            public SeatPhysics(CrewVisuals crew, Vector3 kick)
            {
                scene = SceneManager.CreateScene("Seat physics " + crew.root.GetInstanceID() + "-" + crew.simulatedHit,
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                world = scene.GetPhysicsScene();
                Wall("Seat backs", new(0,1.3f,-.87f), new(2,1.6f,.12f));
                Wall("Roof", new(0,2.04f,0), new(2,.1f,2));
                Wall("Console", new(0,.945f,.27f), new(2,.36f,.32f));
                Wall("Glass", new(0,1.56f,.41f), new(2,.9f,.06f));
                Wall("Floor", new(0,.47f,0), new(2,.1f,2));
                for (int i=-1;i<=1;i+=2)
                    Wall("Door",new(.97f*i,1.3f,0),new(.1f,1.6f,2));

                // Allow light hits to stay inside the belt and neck limits.
                // Recoil is normalised by the host to a magnitude of 0.4 to 1.
                kick *= Mathf.Lerp(.25f,.94f,Mathf.InverseLerp(.4f,1,kick.magnitude));
                for (int i=0;i<2;i++)
                {
                    firstOwnLink = links.Count;
                    occupants[i] = new Occupant(this,crew.bodies[i],i==0 ? crew.driver : crew.navigatorPaws,
                        i==0, kick);
                }
            }

            GameObject Node(string name, Vector3 center, Quaternion rotation)
            {
                var node = new GameObject(name);
                SceneManager.MoveGameObjectToScene(node,scene);
                node.transform.SetPositionAndRotation(center, rotation);
                return node;
            }

            void Wall(string name, Vector3 center, Vector3 size)
            {
                Node(name,center,Quaternion.identity).AddComponent<BoxCollider>().size=size;
            }

            Rigidbody Link(string name, Vector3 start, Vector3 end, float radius, float mass)
            {
                Vector3 axis = end-start;
                var node = Node(name,(start+end)*.5f,Quaternion.FromToRotation(Vector3.up,axis.normalized));
                var shape = node.AddComponent<CapsuleCollider>();
                shape.radius = radius;
                shape.height = Mathf.Max(radius*2,axis.magnitude+radius*2);
                var rb = node.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.useGravity = false;
                rb.linearDamping = 1.8f;
                rb.angularDamping = 2.8f;
                rb.maxAngularVelocity = 16;
                rb.solverIterations = 18;
                rb.solverVelocityIterations = 6;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                // The stylised heads and short upper arms overlap in the rest pose.
                // Suppress self contacts only. The other occupant still blocks the arms.
                for (int i=firstOwnLink;i<links.Count;i++) Physics.IgnoreCollision(shape,links[i]);
                links.Add(shape);
                return rb;
            }

            static ConfigurableJoint Bind(Rigidbody child, Rigidbody parent, Vector3 pivot,
                float pitch, float yaw, float roll, float stiffness, float damping, Vector3 hinge = default)
            {
                var joint = child.gameObject.AddComponent<ConfigurableJoint>();
                joint.autoConfigureConnectedAnchor = false;
                joint.connectedBody = parent;
                joint.anchor = child.transform.InverseTransformPoint(pivot);
                joint.connectedAnchor = parent ? parent.transform.InverseTransformPoint(pivot) : pivot;
                Vector3 axis = hinge.sqrMagnitude > .0001f ? hinge.normalized : Vector3.right;
                Vector3 up = Mathf.Abs(axis.y) < .95f ? Vector3.up : Vector3.forward;
                joint.axis = child.transform.InverseTransformDirection(axis);
                joint.secondaryAxis = child.transform.InverseTransformDirection(Vector3.ProjectOnPlane(up,axis).normalized);
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
                joint.lowAngularXLimit = new SoftJointLimit { limit = -pitch };
                joint.highAngularXLimit = new SoftJointLimit { limit = pitch };
                joint.angularYLimit = new SoftJointLimit { limit = yaw };
                joint.angularZLimit = new SoftJointLimit { limit = roll };
                joint.rotationDriveMode = RotationDriveMode.Slerp;
                joint.slerpDrive = new JointDrive { positionSpring=stiffness, positionDamper=damping, maximumForce=350 };
                joint.projectionMode = JointProjectionMode.PositionAndRotation;
                joint.projectionDistance = .008f;
                joint.projectionAngle = 6;
                return joint;
            }

            sealed class Occupant
            {
                readonly Transform model, head;
                readonly Rigidbody trunk, skull;
                readonly Vector3 modelPoint;
                readonly Quaternion initial;
                readonly Vector3 headOrigin;
                readonly Arm[] arms = new Arm[2];

                public void ResetHead() { if (head) head.localPosition = headOrigin; }

                public Occupant(SeatPhysics rig, Transform model, Paw[] paws, bool driver, Vector3 kick)
                {
                    this.model = model;
                    head = model.Find("Head");
                    headOrigin = head.localPosition;
                    initial = model.localRotation;
                    Vector3 origin = model.localPosition;
                    Vector3 hip = origin - initial*Vector3.up*.62f;
                    Vector3 neck = origin - initial*Vector3.up*.19f;
                    trunk = rig.Link("Torso",hip,neck,.159f,12);
                    modelPoint = trunk.transform.InverseTransformPoint(origin);
                    skull = rig.Link("Head",origin-Vector3.up*.05f,origin+Vector3.up*.05f,.206f,4);
                    Bind(trunk,null,hip,driver?16:24,12,19,driver?340:235,42);
                    Bind(skull,trunk,neck,27,30,22,32,3.8f);
                    for (int i=0;i<2;i++) arms[i] = new Arm(rig,paws[i],trunk,driver,kick);
                    trunk.AddForce(kick*(driver?2.7f:3.6f),ForceMode.VelocityChange);
                    skull.AddForce(kick*(driver?4.6f:5.7f),ForceMode.VelocityChange);
                }

                public void Pose(float weight)
                {
                    var rest = model.localRotation;
                    var driven = trunk.transform.TransformPoint(modelPoint);
                    model.localPosition = Vector3.Lerp(model.localPosition,driven,weight);
                    model.localRotation = Quaternion.Slerp(rest,trunk.rotation,weight);
                    var neck = Quaternion.Inverse(trunk.rotation)*skull.rotation*initial;
                    if (head.gameObject.activeSelf)
                    {
                        // FBX head and torso share an origin. Translate as well as rotate
                        // so the visible head pivots at the simulated neck.
                        Vector3 offset = Quaternion.Inverse(trunk.rotation)*(skull.position-driven);
                        head.localPosition = headOrigin + offset*weight;
                        head.localRotation = Quaternion.Slerp(Quaternion.identity,neck,weight)*head.localRotation;
                    }
                    foreach (var arm in arms) arm.Pose(weight);
                }
            }

            void ResetHeadOffsets()
            {
                foreach (var person in occupants) person.ResetHead();
            }

            sealed class Arm
            {
                readonly Paw paw;
                readonly Rigidbody upper, lower, hand;
                readonly Vector3 shoulder, elbow;
                readonly Quaternion grip;
                readonly ConfigurableJoint wheel;

                public Arm(SeatPhysics rig, Paw paw, Rigidbody trunk, bool driver, Vector3 kick)
                {
                    this.paw = paw;
                    var a = paw.Shoulder;
                    var b = paw.Elbow;
                    var c = paw.Hand.localPosition;
                    grip = paw.Hand.localRotation;
                    upper = rig.Link("Upper arm",a,b,.067f,1.15f);
                    lower = rig.Link("Forearm",b,c,.056f,.8f);
                    hand = rig.Link("Glove",c-Vector3.up*.02f,c+Vector3.up*.02f,.063f,.42f);
                    shoulder = upper.transform.InverseTransformPoint(a);
                    elbow = lower.transform.InverseTransformPoint(b);
                    Bind(upper,trunk,a,62,47,45,11,1.1f);
                    Bind(lower,upper,b,65,6,6,5,.55f,Vector3.Cross(b-a,c-b));
                    Bind(hand,lower,c,28,28,25,1.3f,.11f);
                    if (driver) wheel = Bind(hand,null,c,55,55,55,1,.1f);
                    upper.AddForce(kick*2.7f,ForceMode.VelocityChange);
                    lower.AddForce(kick*3.3f,ForceMode.VelocityChange);
                    if (!driver) hand.AddForce(kick*4.5f,ForceMode.VelocityChange);
                }

                public void Pose(float weight)
                {
                    var gripPoint = paw.Hand.localPosition;
                    if (wheel) wheel.connectedAnchor = gripPoint;
                    paw.Pose(Vector3.Lerp(paw.Shoulder,upper.transform.TransformPoint(shoulder),weight),
                        Vector3.Lerp(paw.Elbow,lower.transform.TransformPoint(elbow),weight),
                        wheel ? gripPoint : Vector3.Lerp(gripPoint,hand.position,weight),
                        Quaternion.Slerp(paw.Hand.localRotation,hand.rotation*grip,weight));
                }
            }

            public void Apply(float age)
            {
                int target = Mathf.FloorToInt(age / Step);
                while (ticks < target)
                {
                    foreach (var shape in links)
                        shape.attachedRigidbody.AddForce(Vector3.down*3,ForceMode.Acceleration);
                    world.Simulate(Step);
                    ticks++;
                }
                float weight = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,Duration,age));
                foreach (var person in occupants) person.Pose(weight);
            }

            public void Dispose()
            {
                ResetHeadOffsets();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
