using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReturnToHome
{
    public sealed class SurfaceSweeper : MonoBehaviour
    {
        [SerializeField] SurveyOperation operation;
        [SerializeField] Rigidbody chassis;
        [SerializeField] Transform dock;

        const int LaneCount = 8;
        const float RideHeight = .45f;
        const float Clearance = .90f;
        const float ArrivalDistance = .80f;
        static readonly float[] DetourAngles = { 36, 68, 108, 150, 180 };

        enum Job { Docked, Outbound, Sweeping, Returning }

        readonly MineralLoad cargo = new(), sample = new();
        readonly List<Vector3> trail = new();
        readonly RaycastHit[] obstacles = new RaycastHit[16];
        readonly Collider[] overlaps = new Collider[12];
        Vector3 dockAnchor, dockForward, dockRight, laneStart, laneEnd, detour;
        Job job;
        int lane, emptyLanes, dockRevision = -1, waitRevision = -1;
        float speed, bestDistance, progressTime, pauseUntil, detourUntil, nextSample;
        bool began, collectedOnLane;

        ExcavationPlanet Planet => operation.planet;
        Vector3 Ground(Vector3 position) => Planet.Surface(position);
        Vector3 Up(Vector3 position) => (position - Planet.transform.position).normalized;

        void FixedUpdate()
        {
            int level = operation.Level(Facility.Sweeper);
            if (level == 0 || operation.Ending)
            {
                if (dock.gameObject.activeSelf) dock.gameObject.SetActive(false);
                if (chassis.gameObject.activeSelf) chassis.gameObject.SetActive(false);
                return;
            }
            if (!began) Deploy();
            if (dockRevision != Planet.Revision) PlaceDock();

            float dt = Time.fixedDeltaTime;
            Vector3 position = chassis.position;
            Vector3 ground = Ground(position);
            Vector3 rest = ground + Up(ground) * RideHeight;
            if ((rest - position).sqrMagnitude > .28f * .28f)
            {
                speed = 0;
                Vector3 settle = Vector3.MoveTowards(position, rest, 4f * dt);
                if (BodyPathClear(position, settle, Up(position))) chassis.MovePosition(settle);
                return;
            }

            double capacity = 140 * Math.Pow(1.8, level - 1);
            if (job == Job.Docked)
            {
                chassis.MoveRotation(Quaternion.RotateTowards(chassis.rotation, dock.rotation, 150 * dt));
                if (Time.time < pauseUntil) return;
                operation.Deliver(cargo, capacity);
                if (waitRevision == Planet.Revision) return;
                trail.Clear();
                ChangeJob(Job.Outbound);
                return;
            }

            Vector3 target = job switch
            {
                Job.Outbound => laneStart,
                Job.Sweeping => laneEnd,
                _ => trail.Count > 0 ? trail[^1] : dock.position
            };
            target = Ground(target);
            target += Up(target) * RideHeight;
            float distance = Vector3.Distance(position, target);

            if (distance <= ArrivalDistance)
            {
                Arrive();
                return;
            }
            if (Time.time < pauseUntil) return;

            if (distance < bestDistance - .35f)
            {
                bestDistance = distance;
                progressTime = Time.time;
            }
            if (Time.time - progressTime > 8)
            {
                if (job == Job.Returning)
                {
                    if (trail.Count > 0) trail.RemoveAt(trail.Count - 1);
                    ChangeJob(Job.Returning);
                    pauseUntil = Time.time + .8f;
                }
                else FinishLane();
                return;
            }

            Vector3 up = Up(position);
            Vector3 heading = Vector3.ProjectOnPlane(target - position, up).normalized;
            if (!Drive(position, heading, up, distance, level, dt, out Vector3 travelHeading)) return;

            if (job != Job.Returning)
            {
                if (trail.Count == 0 || Vector3.Distance(position, trail[^1]) >= 2.2f)
                    trail.Add(position);
                if (job == Job.Sweeping && Time.time >= nextSample)
                    Collect(ground, travelHeading, level, capacity);
            }
        }

        void Deploy()
        {
            dockAnchor = dock.position;
            Vector3 normal = Up(dockAnchor);
            dockForward = Vector3.ProjectOnPlane(dock.forward, normal).normalized;
            dockRight = Vector3.Cross(normal, dockForward);
            PlaceDock();
            dock.gameObject.SetActive(true);
            chassis.transform.SetPositionAndRotation(dock.position + Up(dock.position) * RideHeight, dock.rotation);
            chassis.gameObject.SetActive(true);
            PlanLane();
            ChangeJob(Job.Docked);
            pauseUntil = Time.time + .65f;
            began = true;
        }

        void PlaceDock()
        {
            Vector3 ground = Ground(dockAnchor);
            dock.SetPositionAndRotation(ground, Quaternion.LookRotation(dockForward, Up(ground)));
            dockRevision = Planet.Revision;
        }

        void ChangeJob(Job next)
        {
            job = next;
            speed = 0;
            bestDistance = float.PositiveInfinity;
            progressTime = Time.time;
            detourUntil = 0;
            pauseUntil = 0;
        }

        void PlanLane()
        {
            int row = lane % LaneCount;
            float width = 12 + row * .75f;
            float direction = row % 2 == 0 ? 1 : -1;
            Vector3 center = dockAnchor + dockForward * (9 + 6.5f * row);
            laneStart = center - dockRight * (direction * width);
            laneEnd = center + dockRight * (direction * width);
        }

        void Arrive()
        {
            switch (job)
            {
                case Job.Outbound:
                    ChangeJob(Job.Sweeping);
                    break;
                case Job.Sweeping:
                    FinishLane();
                    break;
                case Job.Returning:
                    if (trail.Count > 0)
                    {
                        trail.RemoveAt(trail.Count - 1);
                        bestDistance = float.PositiveInfinity;
                        progressTime = Time.time;
                    }
                    else
                    {
                        ChangeJob(Job.Docked);
                        pauseUntil = Time.time + .7f;
                    }
                    break;
            }
        }

        void FinishLane()
        {
            emptyLanes = collectedOnLane ? 0 : emptyLanes + 1;
            if (emptyLanes >= LaneCount)
            {
                waitRevision = Planet.Revision;
                emptyLanes = 0;
            }
            collectedOnLane = false;
            lane++;
            PlanLane();
            ChangeJob(Job.Returning);
        }

        void Collect(Vector3 ground, Vector3 heading, int level, double capacity)
        {
            nextSample = Time.time + .36f;
            float brush = 3.8f + Mathf.Min(3, level * .42f);
            if (!ClearPath(chassis.position, heading, brush * .83f, out Vector3 intakePosition)) return;
            Vector3 intake = Ground(intakePosition);
            Planet.Cut(intake, brush,
                Mathf.Min(.65f, .30f + level * .065f), 0, sample, capacity - cargo.Total);
            if (sample.Total > 0) collectedOnLane = true;
            operation.Discover(sample, 0);
            sample.MoveTo(cargo, double.MaxValue);
            if (capacity - cargo.Total >= .001) return;
            laneStart = Vector3.MoveTowards(ground, Ground(laneEnd), 1.6f);
            ChangeJob(Job.Returning);
        }

        bool Drive(Vector3 position, Vector3 goal, Vector3 up, float distance, int level, float dt, out Vector3 heading)
        {
            heading = Vector3.zero;
            float preview = Mathf.Min(2.5f, distance);
            Vector3 desired = Steering(position, goal, up, preview);
            if (desired.sqrMagnitude < .5f)
            {
                speed = 0;
                return false;
            }
            Quaternion target = Quaternion.LookRotation(desired, up);
            Quaternion rotation = Quaternion.RotateTowards(chassis.rotation, target, 142 * dt);
            chassis.MoveRotation(rotation);
            float turn = Vector3.Angle(rotation * Vector3.forward, desired);
            float cruise = 4.0f + Mathf.Min(2.4f, Mathf.Sqrt(level) * .85f);
            if (job == Job.Returning && trail.Count < 2) cruise = Mathf.Min(cruise, 1.5f + distance);
            float targetSpeed = turn > 30 ? 0 : cruise * Mathf.Clamp01(distance / 2);
            speed = Mathf.MoveTowards(speed, targetSpeed, (targetSpeed > speed ? 5f : 13f) * dt);
            if (turn > 42 || speed < .05f) return false;
            heading = Vector3.ProjectOnPlane(rotation * Vector3.forward, up).normalized;
            float step = Mathf.Min(speed * dt, distance);
            if (!ClearPath(position, heading, step, out Vector3 next))
            {
                speed = 0;
                detourUntil = 0;
                return false;
            }
            chassis.MovePosition(next);
            return true;
        }

        Vector3 Steering(Vector3 position, Vector3 goal, Vector3 up, float preview)
        {
            Vector3 currentDetour = Vector3.ProjectOnPlane(detour, up).normalized;
            if (Time.time < detourUntil && ClearPath(position, currentDetour, preview, out _))
                return currentDetour;
            if (ClearPath(position, goal, preview, out _)) return goal;

            float firstTurn = Vector3.SignedAngle(goal, chassis.rotation * Vector3.forward, up) < 0 ? -1 : 1;
            foreach (float angle in DetourAngles)
            {
                Vector3 a = Quaternion.AngleAxis(angle * firstTurn, up) * goal;
                Vector3 b = Quaternion.AngleAxis(-angle * firstTurn, up) * goal;
                if (ClearPath(position, a, preview, out _)) detour = a;
                else if (ClearPath(position, b, preview, out _)) detour = b;
                else continue;
                detourUntil = Time.time + .85f;
                return detour;
            }
            return Vector3.zero;
        }

        bool ClearPath(Vector3 position, Vector3 heading, float distance, out Vector3 next)
        {
            next = position;
            if (heading.sqrMagnitude < .5f) return false;

            Vector3 start = Ground(position);
            Vector3 up = Up(start);
            Vector3 previous = start;
            int probes = distance > .8f ? 3 : 1;
            float interval = distance / probes;
            for (int i = 1; i <= probes; i++)
            {
                Vector3 ground = Ground(start + heading * (i * interval));
                float height = Vector3.Dot(ground - previous, up);
                if (height > .075f + .70f * interval || height < -.075f - .63f * interval) return false;
                previous = ground;
            }
            next = previous + Up(previous) * RideHeight;
            return BodyPathClear(position, next, up);
        }

        bool BodyPathClear(Vector3 from, Vector3 to, Vector3 up)
        {
            Vector3 move = to - from;
            float length = move.magnitude;
            if (length < .0001f) return true;
            Vector3 lift = up * .52f;
            int count = Physics.SphereCastNonAlloc(from + lift, Clearance, move / length,
                obstacles, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = obstacles[i];
                if (hit.collider.attachedRigidbody == chassis) continue;
                if (Planet.IsTerrain(hit.collider) && Vector3.Dot(hit.normal, up) > .66f) continue;
                return false;
            }
            count = Physics.OverlapSphereNonAlloc(to + lift, Clearance, overlaps, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (overlaps[i].attachedRigidbody != chassis && !Planet.IsTerrain(overlaps[i])) return false;
            return true;
        }
    }
}
