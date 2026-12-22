using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WrongWay
{
    public sealed partial class CoopSession
    {
        private void Farm(Page back)
        {
            panel.sizeDelta = new Vector2(1020,610);
            panel.GetComponent<Image>().color = new Color32(17,34,40,255);
            var gold = new Color32(247,175,65,255);
            var cream = new Color32(255,244,215,255);
            var dim = new Color32(158,183,181,255);
            var teal = new Color32(37,66,72,255);

            void TextAt(Transform parent,string value,float x,float y,float width,int size,Color color,
                TextAlignmentOptions alignment = TextAlignmentOptions.Left)
            {
                var text = Label((RectTransform)parent,value,0,size);
                text.rectTransform.anchoredPosition = new Vector2(x,y);
                text.rectTransform.sizeDelta = new Vector2(width,32);
                text.alignment = alignment;
                text.color = color;
                text.fontStyle = FontStyles.Bold;
                text.textWrappingMode = TextWrappingModes.NoWrap;
            }
            Button Row(string name,float x,float y,float width,float height,Color color,bool active,UnityEngine.Events.UnityAction click)
            {
                var row = Action("",y,click,x,width);
                row.name = name;
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(width,height);
                row.targetGraphic.color = color;
                var colors = row.colors;
                colors.normalColor = colors.disabledColor = Color.white;
                colors.highlightedColor = new Color(1.25f,1.25f,1.25f,1);
                colors.pressedColor = new Color(.8f,.8f,.8f,1);
                row.colors = colors;
                row.interactable = active;
                return row;
            }
            TextAt(panel,"FARM   /   "+(back == Page.Home ? "SOLO" : "CO-OP"),-282,259,384,31,cream);
            TextAt(panel,$"BALANCE   {Career.Money}",320,259,304,24,gold,TextAlignmentOptions.Right);
            TextAt(panel,"DELIVERIES     /     600 M",-273,199,400,17,dim);
            TextAt(panel,"TIME      BASE PAY",-15,199,155,15,dim,TextAlignmentOptions.Right);
            for (int i=0;i<RallyStage.All.Length;i++)
            {
                int index=i;
                bool open = i<=Career.Unlocked;
                bool latest = i==Career.Unlocked;
                var stage=RallyStage.All[i];
                var order=Career.Orders[i];
                var row=Row("Stage "+i,-204,140-68*i,542,61,latest ? gold : open ? teal : new Color32(26,48,54,255),open,() =>
                {
                    if (index>Career.Unlocked) return;
                    RallyStage.Select(index);
                    Career.Vehicle = Career.Selected;
                    if (back==Page.Home) SceneManager.LoadScene("StraightTrack");
                    else Begin(back==Page.Local,null);
                });
                Color fg=latest ? new Color32(24,43,47,255) : open ? cream : dim;
                TextAt(row.transform,$"{i+1:00}",-237,0,38,21,fg);
                TextAt(row.transform,stage.Name,-67,11,266,21,fg);
                TextAt(row.transform,order.crop+"   /   "+StageWeather.Title(stage.Weather),-51,-13,298,15,fg);
                TextAt(row.transform,$"{order.seconds/60}:{order.seconds%60:00}",136,0,64,18,fg);
                TextAt(row.transform,open ? "+"+order.fee : "LOCKED",211,0,84,open ? 19 : 14,fg,TextAlignmentOptions.Right);
            }
            var farm = new GameObject("Homestead",typeof(RectTransform),typeof(FarmView)).GetComponent<FarmView>();
            farm.transform.SetParent(panel,false);
            farm.rectTransform.sizeDelta = new Vector2(374,116);
            farm.rectTransform.anchoredPosition = new Vector2(285,152);
            farm.raycastTarget = false;
            int level = Career.Farm;
            bool complete = level>=Career.Improvements.Length;
            var upgrade=complete ? ("FARM COMPLETE",0) : Career.Improvements[level];
            bool canExpand=!complete && Career.Money>=upgrade.Item2;
            var expand = Row("Farm",285,63,374,48,teal,canExpand,() =>
            {
                if (Career.Expand()) Open(Page.Stages,back);
            });
            TextAt(expand.transform,complete ? upgrade.Item1 : $"ADD {upgrade.Item1}    /    {upgrade.Item2}",0,0,356,17,canExpand ? gold : dim,TextAlignmentOptions.Center);
            TextAt(panel,"GARAGE",284,9,372,17,dim);
            for (int i=0;i<Career.Cars.Length;i++)
            {
                int index=i;
                var car=Career.Cars[i];
                bool selected=Career.Selected==i;
                bool locked=car.stage>Career.Unlocked;
                bool owned=Career.Owned(i);
                bool allowed=!selected && !locked && (owned || Career.Money>=car.cost);
                var row=Row("Car "+i,285,-40-i*61,374,54,selected ? new Color32(46,91,85,255) : teal,allowed,() =>
                {
                    if (Career.Choose(index)) Open(Page.Stages,back);
                });
                TextAt(row.transform,car.name,-118,0,106,18,locked ? dim : cream);
                TextAt(row.transform,car.speed+" KM/H",-14,0,105,15,dim);
                string status=selected ? "IN USE" : locked ? $"WIN {car.stage:00}" : owned ? "SELECT" : "BUY "+car.cost;
                TextAt(row.transform,status,110,0,122,16,allowed || selected ? gold : dim,TextAlignmentOptions.Right);
            }
            TextAt(panel,"Beat the clock to open the next route. Faster deliveries earn more.",-140,-259,670,18,cream);
            var exit = Row("Back",378,-258,190,49,teal,true,()=>Open(back));
            TextAt(exit.transform,"BACK",0,0,166,19,cream,TextAlignmentOptions.Center);
        }
    }
}
