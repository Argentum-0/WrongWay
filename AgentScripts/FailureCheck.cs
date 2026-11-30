using UnityEngine;
using WrongWay;
var old = Object.FindFirstObjectByType<RaceSession>();
old.Restart();
await Wait.Until(() => Object.FindFirstObjectByType<RaceSession>() != old);
var race = Object.FindFirstObjectByType<RaceSession>();
await Wait.Until(() => race.State == RaceState.Running);
race.TogglePause();
float pausedTime = race.Elapsed;
await System.Threading.Tasks.Task.Delay(250);
bool pausePassed = race.State == RaceState.Paused && Time.timeScale == 0 && race.Elapsed == pausedTime;
race.TogglePause();
try
{
    Time.timeScale = 20;
    await Wait.Until(() => race.Elapsed > 66, timeoutMs: 15000);
}
finally { Time.timeScale = 1; }
bool stillRunning = race.State == RaceState.Running;
race.Finish(true, "First stage complete.");
float finishTime = race.Elapsed;
await System.Threading.Tasks.Task.Delay(250);
bool stoppedAtFinish = race.Elapsed == finishTime && race.ui.timer.text.StartsWith("01:");
race.Restart();
await Wait.Until(() => Object.FindFirstObjectByType<RaceSession>() != race);
race = Object.FindFirstObjectByType<RaceSession>();
bool cleanRestart = race.State == RaceState.Countdown && race.Elapsed == 0;
await Wait.Until(() => race.State == RaceState.Running);
race.car.Body.position = new Vector3(10, .1f, 10);
await Wait.Until(() => race.State == RaceState.Lost);
return new { pausePassed, stillRunning, finishTime, stoppedAtFinish, cleanRestart, offRoadResult = race.ResultReason, resultPanel = race.ui.resultPanel.activeSelf };
