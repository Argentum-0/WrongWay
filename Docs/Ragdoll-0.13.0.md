# WrongWay 0.13.0 — суставная физика экипажа

Два локальных клиента Unity 6000.3.5f2, Farm Lane, машина Farm. Автоматический водитель направляет автомобиль в первое дорожное ограждение. Штурман держит карту до удара и подбирает её после падения. Затем водитель перезапускает заезд по сети.

| Показатель | Цель 30 км/ч | Цель 58 км/ч |
|---|---:|---:|
| Максимальный продольный сдвиг крота | 6,4 см | 17,1 см |
| Максимальный продольный сдвиг бобра | 10,3 см | 25,2 см |
| Пиковый угол шеи по двум клиентам | 14,3° | 27,1° |
| Максимальный зазор между связанными телами | < 0,05 мм | < 0,27 мм |
| Урон на обоих клиентах | 12% | 23% |
| Штраф за столкновение | 3 с | 3 с |

Скорости в таблице — целевые значения контроллера. Сдвиг измеряется у корня модели относительно штатной позиции по продольной оси салона на клиенте напарника. Угол и зазоры измеряются между физическими телами, без креплений к неподвижным опорам. В обеих попытках были активны 16 динамических тел и 18 соединений. После восстановления активных соединений не осталось. При подборе карты урон сохранился. При рестарте оба клиента вернулись к нулевому урону, без штрафа, с пределом 60 км/ч.

Проверялись фронтальные удары с автоматическим вводом. Визуальная оценка из салона живыми игроками, боковые аварии и игра через Relay в этот тест не входят.

## Повторение

Скопировать AgentScripts/BuildRagdoll13.cs в Assets/BuildCareer.cs на время сборки. Запустить Unity с аргументами `-batchmode -quit -projectPath . -executeMethod BuildCareer.Build -pair`. После сборки убрать временную копию из Assets. Тест использует профиль WrongWay.QA.Career.

Выполнить из корня проекта в PowerShell, затем проверить журналы через Python.
```powershell
foreach($mode in 'fast','slow'){
$opts="-batchmode -force-d3d11 -screen-width 640 -screen-height 360 -$mode -radio"
$hostGame=Start-Process -FilePath 'Builds/Ragdoll13/WrongWay.exe' -WindowStyle Hidden -PassThru -ArgumentList "$opts -driver -logFile Logs/Ragdoll13-$mode-driver.log"
Start-Sleep -Seconds 3
$guest=Start-Process -FilePath 'Builds/Ragdoll13/WrongWay.exe' -WindowStyle Hidden -PassThru -ArgumentList "$opts -navigator -logFile Logs/Ragdoll13-$mode-navigator.log"
if(!$hostGame.WaitForExit(140000) -or !$guest.WaitForExit(125000)){throw 'Timeout'}
Select-String -Path "Logs/Ragdoll13-$mode-*.log" -Pattern 'JOINTS |CRASH |RECOVER |RESET |Exception' | Select-Object -First 10 -ExpandProperty Line
}
python -B AgentScripts/CheckRagdoll13.py
```
