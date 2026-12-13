using System.Collections.Generic;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    // The fakes of the Core contracts (Scripts/Core/Enemies/Contracts.cs); the fakes of the network links are in Tests/Game/Fakes.cs.

    /// <summary>A player as robots see it, fully controlled by the test.</summary>
    public class FakeIntruder : IIntruder
    {
        public ulong ClientId { get; set; }
        public Vector3 Position { get; set; }
        public float Height { get; set; } = 1.8f;
        public bool IsCrouching { get; set; }
        public bool IsDown { get; set; }
        public float GroundSpeed { get; set; }
        public Vector3 GroundVelocity { get; set; }
        public int CarriedColor = -1;
        public int Hits;

        public bool Carries(int color) => color == CarriedColor;
        public Stealth.Player.DownCause LastCause;
        /// <summary>A hit puts it down (one hit and you lie), as in the game.</summary>
        public bool FallsWhenHit;
        public bool CanBeCarried { get; set; }
        public void HitServer(Vector3 source, Stealth.Player.DownCause cause = Stealth.Player.DownCause.Servant)
        {
            Hits++;
            LastCause = cause;
            if (FallsWhenHit) { IsDown = true; CanBeCarried = true; }
        }
    }

    /// <summary>Records what a <see cref="RobotBrain"/> asks its body to do.</summary>
    public class FakeBody : IRobotBody
    {
        public Vector3 Position { get; set; }
        public bool Arrived { get; set; }
        public Vector3? Destination;
        public float Speed;
        public bool Stopped;
        public float Turned;
        public int PatrolRequests;
        public int BackupCalls;
        public readonly List<(Vector3 at, float radius)> Alarms = new();
        public readonly List<IIntruder> Attacks = new();

        public void MoveTo(Vector3 destination, float speed)
        {
            Destination = destination;
            Speed = speed;
            Stopped = false;
        }

        public void Move(float speed)
        {
            Speed = speed;
            Stopped = false;
        }

        public void Stop() => Stopped = true;
        public readonly List<Vector3> Faced = new();
        public void Face(Vector3 point, float dt) => Faced.Add(point);
        public void Turn(float degrees) => Turned += degrees;
        public void PatrolToNextPoint() => PatrolRequests++;
        public Vector3 Forward { get; set; } = Vector3.forward;
        public Vector3 NextPoint = new(5f, 0f, 0f);
        public int Plans;
        public Vector3 PlanNextPatrolPoint() { Plans++; return NextPoint; }
        public void Attack(IIntruder target) => Attacks.Add(target);
        public void RaiseAlarm(Vector3 at, float radius) => Alarms.Add((at, radius));
        public Vector3 BackupHeading;
        public void CallForBackup(Vector3 at, Vector3 heading) { BackupCalls++; BackupHeading = heading; }
    }
}
