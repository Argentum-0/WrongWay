using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using WrongWay;
async System.Threading.Tasks.Task Click(Button button)
{
    Canvas.ForceUpdateCanvases();
    var position=RectTransformUtility.WorldToScreenPoint(null,button.GetComponent<RectTransform>().TransformPoint(button.GetComponent<RectTransform>().rect.center));
    var pointer=new PointerEventData(EventSystem.current){position=position};
    var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
    if(hits.Count==0||hits[0].gameObject.GetComponentInParent<Button>()!=button)throw new System.Exception("Button blocked: "+button.name);
    InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=position});
    await System.Threading.Tasks.Task.Delay(100);
    InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=position,buttons=1});
    await System.Threading.Tasks.Task.Delay(100);
    InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=position});
    await System.Threading.Tasks.Task.Delay(150);
}
var race=Object.FindFirstObjectByType<RaceSession>();
if(race.State!=RaceState.Running){race.Restart();await Wait.Until(()=>Object.FindFirstObjectByType<RaceSession>()!=race);race=Object.FindFirstObjectByType<RaceSession>();}
await Wait.Until(()=>race.State==RaceState.Running);
race.Finish(true,"Mouse click check");
await Wait.Until(()=>race.ui.resultPanel.activeSelf);
await Click(race.ui.restart);
await Wait.Until(()=>Object.FindFirstObjectByType<RaceSession>()!=race,because:"Race Again mouse click did not reload the scene");
race=Object.FindFirstObjectByType<RaceSession>();
bool restarted=race.State==RaceState.Countdown&&race.car.transform.position.z<1;
await Wait.Until(()=>race.State==RaceState.Running);
race.Finish(true,"Mouse click check");
await Wait.Until(()=>race.ui.resultPanel.activeSelf);
await Click(race.ui.menu);
await Wait.Until(()=>SceneManager.GetActiveScene().name=="MainMenu",because:"Main Menu mouse click did not load menu");
return new { restarted,menuScene=SceneManager.GetActiveScene().name,eventSystems=Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length,input="MouseState press and release, no Button.onClick.Invoke" };
