using UnityEngine;
using UnityEngine.InputSystem;

namespace WrongWay
{
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeCar : MonoBehaviour
    {
        public WheelCollider[] wheels;
        // Road speeds in km/h at 8200 rpm, long final drive.
        static readonly float[] Gears = { 59, 91, 125, 159, 191, 220 };
        static readonly AnimationCurve TorqueNm = new(
            new Keyframe(1100,145), new Keyframe(3500,350), new Keyframe(5500,480),
            new Keyframe(7500,446), new Keyframe(8200,380));
        public int Gear { get; private set; }
        public bool Reversing { get; private set; }
        float shift, boost, steerInput;
        bool handbrake;
        readonly float[] gravelBite = new float[4];
        float slide, slideSide, pitchLoad, previousForward;
        public static float SteeringLock(float kmh) => 4.5f + 29f/(1 + .00059f*kmh*kmh);

        // Keyboard steering: rapid countersteer and recentering, gentler small corrections at speed.
        void Steer(float dt, float kmh)
        {
            bool correcting = slide > 0 && steerInput*slideSide < 0;
            float rate = steerInput == 0 ? 8f : correcting ? 14f : Steering*steerInput < 0 ? 10f : Mathf.Lerp(6,5.2f,kmh/150);
            Steering = Mathf.MoveTowards(Steering,steerInput,rate*dt);
        }
        public Vector3 EngineState { get; internal set; } = new(1100,0,0); // rpm, load, slip
        public float BrakeSoundLevel { get; internal set; }
        public RallyAudio Sound { get; private set; }
        public bool CanDrive { get; set; }
        public float SpeedKph => Replica ? RemoteSpeed : Body.linearVelocity.magnitude * 3.6f;
        public bool Replica { get; set; }
        public float RemoteSpeed { get; private set; }
        public void ReceiveMotion(float steering, float speed) { Steering = steering; RemoteSpeed = speed; }
        public Rigidbody Body { get; private set; }
        public float Throttle { get; private set; }
        public float Steering { get; private set; }
        internal float Wear { get; set; }
        public event System.Action<Vector3> Impact;
        private void OnCollisionEnter(Collision hit)
        {
            if (Replica || hit.relativeVelocity.sqrMagnitude < 36) return;
            // Only velocity into the obstacle contributes to the impact.
            float strongest = 0;
            Vector3 direction = Vector3.zero;
            for (int i = 0; i < hit.contactCount; i++)
            {
                var normal = hit.GetContact(i).normal;
                float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, normal));
                if (speed <= strongest) continue;
                strongest = speed;
                direction = -normal;
            }
            if (strongest >= 6)
                Impact?.Invoke(transform.InverseTransformDirection(direction) * strongest);
        }
        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.mass = 1090;
            Body.centerOfMass = new Vector3(0, .32f, .06f);
            Body.angularDamping = .42f;
            // The original chassis ends at 1.18 m. Protect the cabin during rolls
            // without moving the tuned centre of mass or changing normal handling.
            var inertia = Body.inertiaTensor;
            var axes = Body.inertiaTensorRotation;
            var cabin = gameObject.AddComponent<BoxCollider>();
            cabin.center = new Vector3(0,1.61f,-.41f);
            cabin.size = new Vector3(1.92f,.90f,1.94f);
            Body.inertiaTensorRotation = axes;
            Body.inertiaTensor = inertia;
            for (int i=0; i<wheels.Length; i++)
            {
                var wheel = wheels[i];
                var forward = wheel.forwardFriction;
                forward.stiffness = .86f;
                forward.asymptoteValue = .78f;
                wheel.forwardFriction = forward;
                var side = wheel.sidewaysFriction;
                // The collider handles suspension and longitudinal grip only.
                side.stiffness = 0;
                wheel.sidewaysFriction = side;
            }
            wheels[0].ConfigureVehicleSubsteps(10, 8, 5);
            Sound = gameObject.AddComponent<RallyAudio>();
        }
        private void Update()
        {
            if (Replica) return;
            var k = Keyboard.current;
            Throttle = CanDrive && k != null ? ((k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0)) : 0;
            steerInput = CanDrive && k != null ? ((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0)) : 0;
            handbrake = CanDrive && k != null && k.leftShiftKey.isPressed;
        }

        private void FixedUpdate()
        {
            if (Replica) return;
            float dt = Time.fixedDeltaTime;
            float forward = Vector3.Dot(Body.linearVelocity, transform.forward);
            float speed = Mathf.Abs(forward);
            float kmh = speed * 3.6f;
            Steer(dt,kmh);
            bool brake = !CanDrive || Keyboard.current?.spaceKey.isPressed == true || Throttle * forward < -.7f;
            bool reverse = forward < -.7f || (speed <= .7f && Throttle < 0);
            shift = Mathf.Max(0, shift-dt);
            Reversing = reverse;
            if (reverse) Gear = 0;
            else if (shift <= 0)
            {
                int old = Gear;
                if (Gear < Gears.Length-1 && kmh > Gears[Gear]*.96f) Gear++;
                else if (Gear > 0 && kmh < Gears[Gear-1]*.79f) Gear--;
                if (old != Gear) shift = .115f;
            }
            float limit = reverse ? 32 : Gears[Gear];
            float load = brake || shift>0 ? 0 : Mathf.Abs(Throttle);
            boost = Mathf.MoveTowards(boost,load,dt*(load>boost ? 2.8f : 5));
            float rpm = Mathf.Clamp(Mathf.Max(1100+boost*2900,8200*kmh/limit),1100,8200);
            float ratio = (8200 * 2*Mathf.PI/60) * wheels[0].radius / (limit/3.6f);
            float drive = TorqueNm.Evaluate(rpm)*ratio*.88f*load*(.55f+.45f*boost);
            drive *= (1 - .30f*Wear)*Mathf.Clamp01((limit-kmh)/.65f) * (reverse ? -1 : 1);
            float angle = Steering*SteeringLock(kmh);
            // Bias AWD torque toward the outside wheels when the car runs wide.
            // Smoothed longitudinal load shift supplements the physical suspension.
            float acceleration = Mathf.Clamp((forward-previousForward)/dt,-12,12);
            previousForward = forward;
            pitchLoad = Mathf.Lerp(pitchLoad,acceleration/12,dt*7);
            if (!CanDrive || forward < 6) slide = 0;
            else if (handbrake && Mathf.Abs(Steering)>.2f)
            {
                if (slide < .1f) slideSide = Mathf.Sign(Steering);
                slide = Mathf.MoveTowards(slide,1,dt*6);
            }
            else
            {
                float release = steerInput*slideSide < 0 ? 3.8f : Throttle>0 && steerInput*slideSide>0 ? .55f : 1.45f;
                slide = Mathf.MoveTowards(slide,0,dt*release);
            }
            float yawRate = Vector3.Dot(Body.angularVelocity,transform.up);
            float request = forward*Mathf.Tan(angle*Mathf.Deg2Rad)/2.44f;
            float yawLimit = 10.5f/Mathf.Max(speed,5);
            float yawError = Mathf.Clamp(request,-yawLimit,yawLimit)-yawRate;
            float bias = Mathf.Clamp(yawError*2.7f,-.58f,.58f)*Mathf.Abs(Steering)*Mathf.InverseLerp(3,10,forward);
            float slip = 0;
            float brakeContact = 0;
            int contacts = 0;
            Vector3 normalSum = Vector3.zero;
            Vector3 tyreForce = Vector3.zero;
            for (int i=0; i<wheels.Length; i++)
            {
                var wheel = wheels[i];
                bool front = i<2;
                bool lockRear = handbrake && !front;
                wheel.steerAngle = front ? angle : 0;
                bool grounded = wheel.GetGroundHit(out var hit);
                float skid = grounded ? Mathf.Abs(hit.forwardSlip) : 0;
                float traction = Mathf.Lerp(1,.32f,Mathf.InverseLerp(.26f,.65f,skid));
                float torque = drive*(front ? .24f : .26f)*traction;
                float braking = brake ? (front ? 1640 : 1170)*(speed>3 ? traction : 1)
                    : load==0 && shift<=0 ? 85 : 0;
                if (grounded)
                {
                    contacts++;
                    normalSum += hit.normal;
                    float corner = ApplyTyre(i,hit, wheel.steerAngle, front, lockRear, skid, speed, out var lateralForce);
                    tyreForce += lateralForce;
                    // Reserve some of the friction circle for turning under power.
                    float budget = Mathf.Lerp(1,.42f,corner);
                    torque *= budget * (i%2==0 ? 1+bias : 1-bias);
                    if (brake && speed>3) braking *= Mathf.Lerp(1,.58f,corner);
                    // Ignore engine drag and wheels in the air. A locked rear pair
                    // contributes less pad sound because the skid already has its own clip.
                    if (lockRear) brakeContact += .32f;
                    else if (brake) brakeContact += .25f * braking / (front ? 1640 : 1170);
                    slip = Mathf.Max(slip, Mathf.Max(Mathf.InverseLerp(.25f,.72f,skid), Mathf.InverseLerp(.78f,1,corner)));
                }
                wheel.motorTorque = lockRear ? 0 : torque;
                wheel.brakeTorque = lockRear ? 3600 : braking;
            }
            if (CanDrive && contacts >= 3 && (slide>0 || (!handbrake && forward>17)))
                AssistCornering(forward, normalSum.normalized, tyreForce);
            EngineState = new Vector3(rpm,load,slip);
            BrakeSoundLevel = CanDrive ? Mathf.Clamp01(brakeContact) : 0;
            Body.AddForce(-.67f*Body.linearVelocity.magnitude*Body.linearVelocity);
            if (CanDrive && speed > .5f && wheels[0].isGrounded) Body.AddForce(-transform.forward*Mathf.Sign(forward)*180);
        }

        // Keyboard assist: track the requested turn rate and curve the velocity
        // in the road plane. No path data, transform rotation or position snapping.
        void AssistCornering(float forward, Vector3 normal, Vector3 tyreForce)
        {
            float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(17,29,forward));
            Vector3 travel = Vector3.ProjectOnPlane(Body.linearVelocity,normal).normalized;
            Vector3 right = Vector3.Cross(normal,travel);
            float drift = Vector3.Dot(transform.forward,right);
            // Use the signed difference between the body and its actual travel direction.
            // A short handbrake pull starts rotation. The throttle sustains the angle,
            // countersteering closes it and blends back into normal steering.
            float slideBlend = Mathf.SmoothStep(0,1,Mathf.Clamp01(slide*2.5f))*Mathf.InverseLerp(6,13,forward);
            if (slideBlend>0)
                SlideControl(normal,travel,right,forward,drift,tyreForce,slideBlend);
            blend *= 1-slideBlend;
            blend *= 1-Mathf.InverseLerp(.16f,.48f,Mathf.Abs(drift));
            float input = Steering*(.58f+.42f*Mathf.Abs(Steering));
            // Preserve gentle taps, with extra authority only near full lock.
            float fullLock = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,1,Mathf.Abs(input)));
            float desiredRate = input*(1+.14f*fullLock)*Mathf.Lerp(.76f,.48f,Mathf.InverseLerp(25,60,forward));
            float currentRate = Vector3.Dot(Body.angularVelocity,normal);
            float yawAccel = (desiredRate-currentRate)*16f - drift*5f;
            Body.AddTorque(normal*(blend*Mathf.Clamp(yawAccel,-6,6)),ForceMode.Acceleration);

            // Account for lateral grip already produced by the four tyres.
            float existing = Vector3.Dot(tyreForce,right)/Body.mass;
            float target = forward*(desiredRate*.62f+currentRate*.38f+drift*4);
            float extra = Mathf.Clamp(target-existing,-22,22);
            float scrub = input*input*forward*.125f;
            Body.AddForce((right*extra-travel*scrub)*blend,ForceMode.Acceleration);
        }

        void SlideControl(Vector3 normal, Vector3 travel, Vector3 right, float forward,
            float drift, Vector3 tyreForce, float blend)
        {
            float steer = Steering*slideSide;
            float counter = Mathf.Clamp01(-steer);
            float throttle = Mathf.Max(0,Throttle);
            float goal = handbrake ? .38f : .11f*throttle+(.08f+.08f*throttle)*Mathf.Clamp01(steer);
            goal *= Mathf.Clamp01(slide*2)*(1-counter);
            float error = goal-drift*slideSide;
            float turn = Mathf.Lerp(.78f,.42f,Mathf.InverseLerp(15,55,forward));
            float rate = turn*(.58f+.42f*steer);
            float yaw = Vector3.Dot(Body.angularVelocity,normal)*slideSide;
            float targetYaw = rate+error*3.4f-counter*.86f;
            float torque = Mathf.Clamp((targetYaw-yaw)*13,-12,12);
            Body.AddTorque(normal*(torque*slideSide*blend),ForceMode.Acceleration);

            float existing = Vector3.Dot(tyreForce,right)/Body.mass;
            float bend = forward*(rate-error*1.25f)*slideSide;
            float lateral = Mathf.Clamp(bend-existing,-22,22);
            float drag = forward*(handbrake ? .17f : .06f)*Mathf.Abs(drift)*2;
            Body.AddForce((right*lateral-travel*drag)*blend,ForceMode.Acceleration);
        }

        // Reduced Pacejka lateral response. Resolve each patch in the road plane,
        // including body rotation, so front and rear slip evolve independently.
        float ApplyTyre(int index, WheelHit hit, float steer, bool front, bool locked, float skid, float speed, out Vector3 lateralForce)
        {
            var normal = hit.normal;
            var heading = Quaternion.AngleAxis(steer,normal) * Vector3.ProjectOnPlane(transform.forward,normal).normalized;
            var right = Vector3.Cross(normal,heading);
            var velocity = Body.GetPointVelocity(hit.point);
            float across = Vector3.Dot(velocity,right);
            float along = Mathf.Abs(Vector3.Dot(velocity,heading));
            float alpha = Mathf.Atan2(across,Mathf.Max(along,4));
            float curve = Mathf.Sin(1.38f*Mathf.Atan((front ? 9.2f : 7.6f)*alpha));
            float combined = 1/Mathf.Sqrt(1+Mathf.Pow(Mathf.Min(skid,1)*1.25f,2));
            float grip = locked ? .24f : (front ? 1.32f : 1.16f)*combined;
            // The four spring readings sum to ~7.3 kN at rest for this 10.7 kN car.
            float patchLoad = Mathf.Clamp(hit.force*1.47f,0,8500);
            // Loose surface over a compact base. Each contact digs in under slip
            // and returns to loose gravel as the tyre rolls onto fresh ground.
            float digging = Mathf.InverseLerp(.04f,.31f,Mathf.Max(Mathf.Abs(alpha),skid));
            float bite = gravelBite[index] = Mathf.MoveTowards(gravelBite[index],digging,
                Time.fixedDeltaTime*(digging>gravelBite[index] ? 4f : 2f));
            float density = Mathf.Lerp(.93f,1.08f,bite);
            var longitudinal = wheels[index].forwardFriction;
            longitudinal.stiffness = .86f*density;
            wheels[index].forwardFriction = longitudinal;
            float transfer = 1 + (front ? -.09f : .09f)*pitchLoad;
            float force = patchLoad*grip*curve*density*transfer;
            // Do not reverse lateral velocity within one physics tick at walking speeds.
            float cap = Body.mass*.17f*Mathf.Abs(across)/Time.fixedDeltaTime;
            lateralForce = -right*Mathf.Clamp(force,-cap,cap);
            Body.AddForceAtPosition(lateralForce,hit.point);
            return Mathf.Abs(curve)*Mathf.Clamp01(speed/8);
        }
    }
}
