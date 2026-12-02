using UnityEngine;
using UnityEngine.InputSystem;

namespace ReturnToHome
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class SurveyPilot : MonoBehaviour
    {
        [SerializeField] Transform eye;
        public SurveyOperation operation;
        [SerializeField] ExcavationPlanet planet;
        [SerializeField, Min(1)] float walkSpeed = 5;
        [SerializeField, Min(1)] float runSpeed = 9;
        [SerializeField, Min(.1f)] float jumpHeight = 2;
        [SerializeField, Min(0)] float gravity = 12.5f;
        [SerializeField, Min(.01f)] float sensitivity = .105f;
        public const float RigSeatHeight = .82f;
        const float ChaseDistance = 6.8f;
        const float VehicleGravity = 8.8f, TruckJumpHeight = 3.4f;
        Rigidbody body;
        CapsuleCollider capsule;
        Camera helmet;
        Vector2 move;
        Vector3 walkingVelocity;
        float yaw, pitch, chasePitch = 23, restFov;
        bool running, jumpPressed, releasedByEscape;
        bool thrust, descend, airborne, climbing, jetActive;
        float fuel=1, blinkTime;
        float groundIgnoreUntil, stepPhase, stepWeight;
        Vector3 eyeRest;
        public bool HasControl { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            helmet = eye.GetComponent<Camera>();
            restFov = helmet.fieldOfView;
            eyeRest=eye.localPosition;
            pitch = Mathf.DeltaAngle(0, eye.localEulerAngles.x);
        }

        void OnEnable() => SetControl(Application.isFocused && !releasedByEscape);

        void SetControl(bool active)
        {
            HasControl = active;
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
            move = Vector2.zero;
            yaw = 0;
            running=jumpPressed=false;
            thrust=descend=jetActive=false;
        }

        void OnApplicationFocus(bool focused) => SetControl(focused && !releasedByEscape && isActiveAndEnabled);
        void OnDisable() { SetControl(false); }

        void Update()
        {
            if(operation.Ending) return;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!Application.isFocused) return;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                releasedByEscape = true;
                SetControl(false);
                return;
            }
            if (releasedByEscape)
            {
                if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
                releasedByEscape = false;
            }
            if (!HasControl) SetControl(true);
            Vector2 look = mouse != null ? mouse.delta.ReadValue() * sensitivity : Vector2.zero;
            yaw += look.x;
            if(operation.ActiveRig==Rig.Crawler) chasePitch=Mathf.Clamp(chasePitch-look.y,8,58);
            else
            {
                pitch=Mathf.Clamp(pitch-look.y,-88,88);
                eye.localRotation=Quaternion.Euler(pitch,yaw,0);
            }
            if (keys == null)
            {
                move = Vector2.zero;
                running=jumpPressed=false;
                thrust = descend = false;
                return;
            }
            move = Vector2.ClampMagnitude(new Vector2(keys.dKey.ReadValue() - keys.aKey.ReadValue(),
                keys.wKey.ReadValue() - keys.sKey.ReadValue()),1);
            jumpPressed |= keys.spaceKey.wasPressedThisFrame;
            running=operation.ActiveRig==Rig.Hand && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            thrust=keys.spaceKey.isPressed;
            descend=keys.leftCtrlKey.isPressed;
        }

        void LateUpdate()
        {
            if(operation.Ending) return;
            float fov=restFov;
            Rig rig=operation.ActiveRig;
            if(rig==Rig.Crawler)
            {
                Vector3 up=transform.up;
                Vector3 forward=Quaternion.AngleAxis(yaw,up)*transform.forward;
                Vector3 pivot=transform.position+up*.86f+forward*.55f;
                Vector3 back=Vector3.Cross(up,forward);
                Vector3 direction=Quaternion.AngleAxis(chasePitch,back)*-forward;
                float distance=ChaseDistance;
                if(Physics.SphereCast(pivot,.23f,direction,out var obstacle,ChaseDistance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    distance=Mathf.Max(.15f,obstacle.distance-.15f);
                Vector3 at=pivot+direction*distance;
                eye.SetPositionAndRotation(at,Quaternion.LookRotation(pivot+forward*1.05f-at,up));
                fov+=3;
            }
            else
            {
                float offset=1.1f;
                if(rig==Rig.Hand)
                {
                    float speed=Vector3.ProjectOnPlane(body.linearVelocity,transform.up).magnitude;
                    float sprint=HasControl?Mathf.InverseLerp(walkSpeed,runSpeed,speed):0;
                    fov+=3.5f*sprint;
                    offset=WalkBob(speed,sprint);
                }
                eye.localPosition=eyeRest+Vector3.up*offset;
                eye.localRotation=Quaternion.Euler(pitch,yaw,0);
            }
            helmet.fieldOfView=Mathf.Lerp(helmet.fieldOfView,fov,1-Mathf.Exp(-10*Time.deltaTime));
        }

        float WalkBob(float speed,float sprint)
        {
            float stride=HasControl && !airborne?Mathf.InverseLerp(.15f,walkSpeed,speed):0;
            stepWeight=Mathf.MoveTowards(stepWeight,stride,Time.deltaTime*7);
            const float cycle=2*Mathf.PI;
            if(stride>0)
                stepPhase=Mathf.Repeat(stepPhase+cycle*Mathf.Lerp(1.85f,2.55f,sprint)*stride*Time.deltaTime,cycle);
            else if(stepWeight==0) stepPhase=0;
            return Mathf.Sin(stepPhase)*Mathf.Lerp(.014f,.019f,sprint)*stepWeight;
        }

        public void Relocate(Vector3 position,Quaternion? facing=null)
        {
            body.position=position; body.linearVelocity=Vector3.zero;
            walkingVelocity=Vector3.zero;
            airborne=climbing=jetActive=jumpPressed=false;
            groundIgnoreUntil=stepPhase=stepWeight=0;
            if(facing.HasValue)
            {
                body.rotation=facing.Value;
                yaw=0;
            }
        }

        public void BeginFlight(Transform baseRoot)
        {
            body.isKinematic=true; capsule.enabled=false;
            transform.SetParent(baseRoot,true);
            transform.position=baseRoot.position+new Vector3(27,12,34);
            transform.LookAt(baseRoot.position+Vector3.down*6);
            eye.localPosition=eyeRest;
            eye.localRotation=Quaternion.identity;
            helmet.fieldOfView=restFov;
            Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
        }

        Vector3 GravityUp(Vector3 position)
        {
            Vector3 radial=(position-planet.transform.position).normalized;
            if(radial.sqrMagnitude<.5f) return body.rotation*Vector3.up;
            Transform camp=operation.camp;
            if(Vector3.Dot(radial,camp.up)<.8f) return radial;
            Vector3 local=camp.InverseTransformPoint(position);
            float radius=new Vector2(local.x,local.z).magnitude;
            float transition=Mathf.SmoothStep(0,1,Mathf.InverseLerp(RegolithField.CampFlatRadius,RegolithField.CampTransitionRadius,radius));
            return Vector3.Slerp(camp.up,radial,transition);
        }

        void FixedUpdate()
        {
            bool jumpRequest=jumpPressed;
            jumpPressed=false;
            if(operation.Ending) return;
            float distance=Vector3.Distance(body.position,planet.transform.position);
            if(blinkTime>0 || distance>RegolithField.Radius+150)
            {
                blinkTime+=Time.fixedDeltaTime;
                operation.Blink(Mathf.Clamp01(1-Mathf.Abs(blinkTime-.5f)*2));
                if(blinkTime>=.5f && distance>RegolithField.Radius+150)
                { operation.Dismount(); Relocate(operation.Berth+Vector3.up*1.5f); body.rotation=Quaternion.identity; }
                if(blinkTime>=1) { blinkTime=0; operation.Blink(0); }
                return;
            }
            float dt=Time.fixedDeltaTime;
            float now=Time.fixedTime;
            bool hand=operation.ActiveRig==Rig.Hand;
            bool crawler=operation.ActiveRig==Rig.Crawler;
            Vector3 up=GravityUp(body.position);
            Quaternion aligned = Quaternion.FromToRotation(body.rotation * Vector3.up,up) * body.rotation;
            aligned *= Quaternion.Euler(0,yaw+(crawler?move.x*88*dt:0),0);
            yaw = 0;
            body.MoveRotation(aligned);

            if(hand && (descend || thrust && (climbing || jumpRequest)) && operation.AtLadder(body.position))
            {
                float climbSpeed=thrust?Mathf.Clamp((operation.LadderTop-body.position.y)/dt,0,5):-5;
                Vector3 ladderStride=Vector3.ProjectOnPlane(aligned*new Vector3(move.x,0,move.y),Vector3.up);
                body.linearVelocity=Vector3.up*climbSpeed+ladderStride*2.5f;
                walkingVelocity=Vector3.zero;
                climbing=airborne=true;
                jetActive=false;
                return;
            }

            Vector3 velocity=body.linearVelocity;
            if(climbing)
            {
                velocity-=Vector3.up*Mathf.Max(0,velocity.y);
                climbing=false;
            }
            float vertical=Vector3.Dot(velocity,up);
            float pull=hand?gravity:VehicleGravity;
            const float probeInset=.115f;
            float probeRange=airborne?.155f:.235f;
            Vector3 foot=body.position+aligned*capsule.center-up*(capsule.height*.5f-capsule.radius-.08f);
            bool hasGround=Physics.SphereCast(foot,capsule.radius-.035f,-up,out RaycastHit hit,probeRange,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool grounded=now>=groundIgnoreUntil && hasGround && Vector3.Dot(hit.normal,up)>.62f
                && (!airborne || Vector3.Dot(velocity,hit.normal)<.2f);
            if(grounded) fuel=Mathf.MoveTowards(fuel,1,dt*.8f);

            Vector3 plane=grounded?hit.normal:up;
            Vector3 desired = aligned * new Vector3(crawler?0:move.x,0,move.y);
            float amount=crawler?Mathf.Abs(move.y):move.magnitude;
            float speed=hand?(running?runSpeed:walkSpeed):operation.Tool.speed;
            desired=Vector3.ProjectOnPlane(desired,plane).normalized*(amount*speed);

            int jetLevel=hand?operation.Level(Facility.Jetpack):0;
            // A jump starts on its own press; a fresh press in the air enables the jetpack.
            if(!thrust || grounded || jetLevel==0) jetActive=false;
            else if(jumpRequest && airborne) jetActive=true;
            bool jet=jetActive && fuel>0;
            if(operation.CanFly || jet)
            {
                airborne=true;
                if(jet) fuel=Mathf.Max(0,fuel-dt/(3+jetLevel));
                float target=thrust?(operation.CanFly?16:7):descend?-12:0;
                Vector3 planar=Vector3.ProjectOnPlane(velocity,up);
                if(!jet) planar=Vector3.MoveTowards(planar,desired,30*dt);
                walkingVelocity=planar;
                body.linearVelocity=planar+up*Mathf.MoveTowards(vertical,target,22*dt);
                return;
            }

            if (grounded)
            {
                Vector3 stride=Vector3.ProjectOnPlane(airborne?velocity:walkingVelocity,plane);
                if(jumpRequest && !crawler)
                {
                    if(stride.sqrMagnitude<.01f && amount>.01f)
                        stride=Vector3.MoveTowards(stride,desired,42*dt);
                    Vector3 along=Vector3.ProjectOnPlane(stride,up).normalized*stride.magnitude;
                    float height=hand?jumpHeight:TruckJumpHeight;
                    airborne=true;
                    groundIgnoreUntil=now+.115f;
                    walkingVelocity=along;
                    body.linearVelocity=along+up*Mathf.Sqrt(2*pull*height);
                }
                else
                {
                    airborne=false;
                    float acceleration=hand?(amount>.01f?42:54):(amount>.01f?32:42);
                    walkingVelocity=Vector3.MoveTowards(stride,desired,acceleration*dt);
                    float snap=Mathf.Clamp((hit.distance-probeInset)/dt,.4f,2.4f);
                    body.linearVelocity=walkingVelocity-plane*snap;
                }
            }
            else
            {
                airborne=true;
                walkingVelocity=Vector3.ProjectOnPlane(velocity,up);
                float fall=Mathf.Max(hand?-40:-19,vertical-pull*dt);
                body.linearVelocity=velocity+up*(fall-vertical);
            }
        }
    }
}
