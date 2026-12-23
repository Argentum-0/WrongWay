using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    public sealed partial class CoopSession
    {
        private void Farm()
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
            TextAt(panel,"FARM   /   GARAGE",-282,259,384,31,cream);
            TextAt(panel,$"BALANCE   {Career.Money}",320,259,304,24,gold,TextAlignmentOptions.Right);
            TextAt(panel,"DELIVERY   /   600 M",-273,199,400,17,dim);
            var stage = RallyStage.Current;
            var order = Career.Orders[0];
            TextAt(panel,stage.Name,-201,130,520,36,cream,TextAlignmentOptions.Center);
            TextAt(panel,order.crop+"   /   "+StageWeather.Title(stage.Weather),-201,86,520,20,dim,TextAlignmentOptions.Center);
            TextAt(panel,$"TIME    {order.seconds/60}:{order.seconds%60:00}        BASE PAY    +{order.fee}",-201,28,520,21,cream,TextAlignmentOptions.Center);
            TextAt(panel,"SELECTED CAR    /    "+Career.Cars[Career.Selected].name,-201,-52,520,22,gold,TextAlignmentOptions.Center);
            TextAt(panel,$"DELIVERIES COMPLETED    {Career.Deliveries}",-201,-135,520,18,dim,TextAlignmentOptions.Center);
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
                if (Career.Expand()) Open(Page.Garage,Page.Home);
            });
            TextAt(expand.transform,complete ? upgrade.Item1 : $"ADD {upgrade.Item1}    /    {upgrade.Item2}",0,0,356,17,canExpand ? gold : dim,TextAlignmentOptions.Center);
            TextAt(panel,"GARAGE",284,9,372,17,dim);
            for (int i=0;i<Career.Cars.Length;i++)
            {
                int index=i;
                var car=Career.Cars[i];
                bool selected=Career.Selected==i;
                bool locked=car.wins>Career.Deliveries;
                bool owned=Career.Owned(i);
                bool allowed=!selected && !locked && (owned || Career.Money>=car.cost);
                var row=Row("Car "+i,285,-40-i*61,374,54,selected ? new Color32(46,91,85,255) : teal,allowed,() =>
                {
                    if (Career.Choose(index)) Open(Page.Garage,Page.Home);
                });
                TextAt(row.transform,car.name,-118,0,106,18,locked ? dim : cream);
                TextAt(row.transform,car.speed+" KM/H",-14,0,105,15,dim);
                string status=selected ? "IN USE" : locked ? $"WINS {Career.Deliveries}/{car.wins}" : owned ? "SELECT" : "BUY "+car.cost;
                TextAt(row.transform,status,110,0,122,16,allowed || selected ? gold : dim,TextAlignmentOptions.Right);
            }
            TextAt(panel,"Deliver on time to unlock cars. Faster deliveries earn more.",-140,-259,670,18,cream);
            var exit = Row("Back",378,-258,190,49,teal,true,()=>Open(Page.Home));
            TextAt(exit.transform,"BACK",0,0,166,19,cream,TextAlignmentOptions.Center);
        }
    }
}
