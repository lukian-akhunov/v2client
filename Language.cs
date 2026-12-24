using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static readonly Dictionary<string,string> translations=DictionaryRu();
 static Dictionary<string,string> DictionaryRu(){
  var map=new Dictionary<string,string>();
  foreach(string pair in catalog.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
   int p=pair.IndexOf('|');map[pair.Substring(0,p)]=pair.Substring(p+1);
  }
  return map;
 }
 bool ru;
 string L(string value){
  if(!ru||string.IsNullOrEmpty(value))return value;
  string result;
  if(translations.TryGetValue(value,out result))return result;
  if(value.StartsWith("Update available  ·  "))return value.Replace("Update available",translations["Update available"]);
  if(value.StartsWith("Saved "))return "Сохранено "+value.Substring(6);
  if(value.StartsWith("Copied "))return value.Replace("Copied ","Скопировано ").Replace(". Paste it under Rules.",". Вставьте в правила.");
  if(value.StartsWith("HTTP / SOCKS5 listening on "))return value.Replace("listening on","на");
  if(value.StartsWith("Operation failed ("))return "Ошибка операции. Проверьте настройки и права на папку.";
  if(value.StartsWith("Missing category "))return value.Replace("Missing category ","Нет категории ").Replace(". Check the rule or update the files.",". Проверьте правило или обновите файлы.");
  if(value.StartsWith("Tested "))return value.Replace("Tested ","Проверено ").Replace(" of "," из ").Replace(" servers"," ");
  if(char.IsDigit(value[0]))return value.Replace(" of "," из ").Replace(" passed HTTPS checks."," прошли проверку HTTPS.").Replace(" Fastest server selected."," Выбран самый быстрый сервер.").Replace(" servers saved."," — сохранено серверов.").Replace(" Skipped ", " Пропущено: ").Replace(" unsupported or malformed entries.",".").Replace(" unsupported server(s) skipped. Other servers remain available."," — пропущено неподдерживаемых серверов.").Replace(" Expires "," До ");
  return value;
 }
 void InitLanguage(){
  if(s.Language<0||s.Language>2)s.Language=0;
  for(int j=0;j<3;j++){int i=j;Click("Lang"+j,()=>Language(i));}
  Resources();
 }
 void Resources(){
  ru=s.Language==2||s.Language==0&&CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
  int i=0;
  foreach(string t in catalog.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
   var pair=t.Split('|');w.Resources["loc"+i++]=ru?pair[1]:pair[0];
  }
 }
 void Language(int i){
  s.Language=i;Resources();rowCache=null;UpdateLabels();
  Text("DetectionStatus","Local EXE detection test");int index=List("Profiles").SelectedIndex;
  ProfileRows();List("Profiles").SelectedIndex=index;
  if(detached!=null)detached.Name=L("Removed connection");
  Get<TextBlock>("Active").Text=Current==null?L("Add a connection"):Current.Name;
  Mode(mode);SetPriority(order,strategy);Labels();Rows();
  if(!busy)Status();else{UpdateEndpoint();CardDelay();Text("State",navigating?(engine==null?"Connecting…":"Switching…"):engine==null?"Disconnected":"Connected");}
  if(tray!=null){
   var menu=tray.ContextMenuStrip.Items;menu[0].Text=L("Open v2client");menu[menu.Count-1].Text=L("Quit");
  }
  for(int j=0;j<3;j++)Toggle("Lang"+j,j==i);
  Text("Heading",new[]{"Home","Connections","Routing","Settings","Applications"}[page]);
  Note("Changes save automatically.");s.Save();
 }
 const string catalog=@"
Settings|Настройки
Home|Главная
Connections|Подключения
Routing|Маршрутизация
＋  Add connection|＋  Добавить подключение
Connect|Подключить
Disconnect|Отключить
Connected|Подключено
Disconnected|Отключено
Connecting…|Подключение…
Switching…|Смена сервера…
Session|Сеанс
↓  Download speed|↓  Загрузка
↑  Upload speed|↑  Отдача
Live rate across traffic handled by v2client, in bytes per second.|Текущая скорость трафика через v2client в байтах в секунду.
Test latency|Проверить пинг
Fastest|Самый быстрый
Last used|Последний
Filter by name, address or protocol|Поиск по названию, адресу или протоколу
Filter|Поиск
Connection name|Название подключения
Use individual server links instead of an HTTPS subscription|Добавить отдельные ссылки на серверы
Save connection|Сохранить подключение
Cancel|Отмена
Select|Выбрать
Refresh|Обновить
Edit|Изменить
Remove|Удалить
Import|Импорт
＋ New|＋ Создать
Duplicate|Копия
Save|Сохранить
Default route|По умолчанию
Through VPN|Через VPN
Direct|Напрямую
Bypass local networks and localhost|Локальные сети и localhost напрямую
Rules|Правила
One per line · geosite:youtube, geoip:direct, a domain, IP or subnet|По одному в строке · geosite:youtube, geoip:direct, домен, IP или подсеть
Block|Блокировать
Geo files|Геоданные
GeoSite  ·  domain categories|GeoSite  ·  категории доменов
GeoIP  ·  address ranges|GeoIP  ·  диапазоны адресов
Check for updates at connection time, at most once a day|Проверять обновления при подключении раз в день
Download / update|Обновить файлы
Available rules|Доступные правила
Choose a category to copy it, then paste it on a new line in Rules.|Нажмите на категорию и вставьте её в правила с новой строки.
DNS and priority|DNS и приоритет
Rule priority|Порядок правил
Applies to lookups inside the client. Apps using their own DNS may bypass these settings.|Для запросов внутри клиента. Приложения со своим DNS могут игнорировать эти настройки.
VPN resolver|DNS через VPN
Direct resolver|Прямой DNS
Use fake IP addresses in TUN mode|Использовать Fake IP в режиме TUN
Host overrides|Замена адресов
One hostname and IP address per line, separated by a space.|По одной паре в строке. Разделяйте имя хоста и IP пробелом.
Connection mode|Режим подключения
System proxy|Системный прокси
Local proxy|Локальный прокси
Local HTTP and SOCKS5 port|Порт HTTP и SOCKS5
DNS over HTTPS for TUN|DNS по HTTPS для TUN
Save network settings|Сохранить настройки сети
Appearance|Оформление
App theme|Тема приложения
Windows default|Как в Windows
Light|Светлая
Dark|Тёмная
Language|Язык
Startup|Автозапуск
Launch v2client when I sign in to Windows|Запускать v2client при входе в Windows
Start in the tray at sign-in instead of opening the window|При входе в Windows запускать в трее
Connect when v2client starts|Подключаться при запуске v2client
Refresh the active subscription on startup|Обновлять активную подписку при запуске
Window buttons|Кнопки окна
Minimize (–) to the tray instead of the taskbar|Сворачивать (–) в трей
Close (×) to the tray instead of quitting|При закрытии (×) убирать в трей
Hiding the window keeps the connection running. To quit and disconnect, right-click the tray icon and choose Quit.|Соединение останется активным. Для выхода нажмите правой кнопкой на значок в трее и выберите «Выход».
Servers|Серверы
Copy address|Скопировать адрес
Restart as administrator|Перезапустить с правами администратора
TUN requires administrator rights.|Для TUN нужны права администратора.
Restart cancelled.|Перезапуск отменён.
Windows could not restart v2client.|Не удалось перезапустить v2client.
Subscription saved. Automatic latency check unavailable.|Подписка сохранена. Автопроверка недоступна.
Open v2client|Открыть v2client
Quit|Выход
Failed|Ошибка
Latency|Задержка
Testing server…|Проверка сервера…
Check failed|Нет ответа
No checks yet|Проверок пока не было
Last HTTPS check|Последняя проверка HTTPS
Clipboard unavailable. Try again.|Буфер обмена недоступен. Попробуйте ещё раз.
Network request failed. Check the URL, certificate and connection.|Ошибка сети. Проверьте адрес, сертификат и подключение.
You can add connections and refresh subscriptions while connected.|Можно добавлять подключения и обновлять подписки без отключения VPN.
Local proxy only. Choose Settings to route Windows traffic.|Работает локальный прокси. Режим можно изменить в настройках.
Select a server or choose Fastest to test the list.|Выберите сервер или нажмите «Самый быстрый».
Manage subscriptions and individual server links here.|Здесь можно добавлять подписки и отдельные серверы.
Valid routing changes save automatically.|Корректные правила сохраняются автоматически.
Changes save automatically.|Изменения сохраняются автоматически.
Add a connection|Добавить подключение
Connection selected.|Подключение выбрано.
Paste an HTTPS subscription, or select individual links and paste one per line.|Вставьте HTTPS-ссылку на подписку или добавьте отдельные ссылки по одной в строке.
Loading servers…|Загрузка серверов…
The last connected server is no longer available.|Последний сервер больше недоступен.
Testing HTTPS through each server…|Проверка HTTPS через каждый сервер…
Checking the new server. Your current server is still active.|Проверка нового сервера. Текущий пока активен.
This server failed the HTTPS check. Your previous server is still selected.|Нет ответа по HTTPS. Остались на предыдущем сервере.
Switch failed. The previous server was restored.|Не удалось переключиться. Восстановлен предыдущий сервер.
Server selection could not be verified. Disconnected.|Не удалось проверить выбор сервера. Соединение закрыто.
Switched servers. Refreshing connections that used the previous server…|Сервер изменён. Обновление соединений…
Switched, but the new selection could not be saved.|Сервер изменён, но выбор не удалось сохранить.
Server switched. Your routing profile is unchanged.|Сервер изменён. Правила маршрутизации сохранены.
Server switched. Some existing connections may use the previous server until reopened.|Сервер изменён. Старые соединения могут использовать предыдущий сервер.
Loading routing data and checking the selected server…|Загрузка правил и проверка сервера…
Local port unavailable. Change the port in Settings.|Порт занят. Выберите другой в настройках.
The engine stopped.|Движок остановился.
Windows proxy enabled for apps that follow system proxy settings.|Системный прокси включён для приложений, которые его поддерживают.
TUN session started. Routing rules are active.|TUN подключён. Правила маршрутизации активны.
Route apps that use the Windows proxy. Other apps and UDP may connect directly.|Для приложений с поддержкой прокси Windows. Остальные программы и UDP могут идти напрямую.
Route device traffic through a virtual adapter. This changes Windows routes and DNS handling.|Трафик идёт через виртуальный адаптер. Меняются маршруты Windows и обработка DNS.
Listen on 127.0.0.1 only. Configure your app to use the HTTP or SOCKS5 port below.|Только на 127.0.0.1. Укажите порт HTTP или SOCKS5 в приложении.
Use a port between 1024 and 65535.|Укажите порт от 1024 до 65535.
Enter a valid HTTPS DNS endpoint.|Укажите корректный HTTPS-адрес DNS.
Settings saved.|Настройки сохранены.
Connection mode saved.|Режим подключения сохранён.
Remove this connection and its servers?|Удалить подключение и его серверы?
Remove connection|Удаление подключения
Add a connection to get started.|Добавьте подписку или отдельный сервер.
Refresh failed. Using the saved server list.|Не удалось обновить подписку. Используется сохранённый список серверов.
Select a subscription to refresh.|Выберите подписку для обновления.
Disconnected.|Соединение закрыто.
Enter a unique routing profile name.|Укажите уникальное имя профиля маршрутизации.
Routing saved.|Правила сохранены.
Routing saved. Reconnect to apply your changes.|Правила сохранены. Переподключитесь для применения.
Routing profile selected.|Профиль маршрутизации выбран.
Profile selected. Reconnect to apply it.|Профиль выбран. Переподключитесь для применения.
Preferences saved.|Настройки сохранены.
Windows sign-in preference saved.|Настройки автозапуска сохранены.
Windows could not update the Startup shortcut.|Не удалось обновить ярлык автозапуска.
Delete this routing profile?|Удалить профиль маршрутизации?
Engine exited. Disconnected.|Движок завершил работу. Соединение закрыто.
The engine stopped during startup.|Движок остановился при запуске.
Add a subscription or server to get started.|Добавьте подписку или сервер.
Only match IP rules against literal IP addresses.|Проверять правила IP только для явных IP-адресов.
Try domain rules first. Resolve unmatched domains for IP rules.|Сначала проверять домены. Для остальных определять IP.
Resolve a hostname when the next rule needs an IP address.|Определять IP, когда он нужен следующему правилу.
Clipboard unavailable.|Буфер обмена недоступен.
Downloading both geo files…|Загрузка геоданных…
Geo files saved. New connections will use them.|Геоданные сохранены. Они применятся при следующем подключении.
Import routing profile|Импорт профиля маршрутизации
Paste an Incy routing JSON object. Review the geo URLs before connecting.|Вставьте JSON из Incy. Перед подключением проверьте адреса геоданных.
Import profile|Импортировать
Could not parse this routing JSON.|Не удалось прочитать JSON маршрутизации.
No local files. Download before using geo categories.|Загрузите файлы для использования геоданных.
Enter a connection name of 1–64 characters.|Укажите название подключения длиной от 1 до 64 символов.
Enter an HTTPS subscription URL.|Укажите HTTPS-адрес подписки.
Subscription did not return HTTP 200.|Сервер подписки не вернул HTTP 200.
Subscription exceeds 2 MiB.|Подписка превышает 2 МиБ.
No supported links found. Use plain or Base64 share links with certificate verification enabled.|Нет поддерживаемых ссылок. Проверьте формат и проверку сертификатов.
The selected server failed both HTTPS checks. Try another server.|Сервер не прошёл обе проверки HTTPS. Попробуйте другой.
Engine could not start. Check the port, server settings and TUN permissions.|Не удалось запустить движок. Проверьте порт, сервер и права TUN.
The selected server has an unsupported configuration. Choose another or refresh the subscription.|Неподдерживаемая конфигурация. Смените сервер или обновите подписку.
Use HTTPS URLs without fragments or credentials.|Используйте HTTPS без фрагментов и учётных данных.
Set both geo download URLs.|Укажите оба адреса геоданных.
Enter one hostname and IP per line, separated by a space.|Укажите домен и IP через пробел по одной паре в строке.
Use a domain, subnet, geosite:group or geoip:group.|Укажите домен, подсеть, geosite:группа или geoip:группа.
Use app:program.exe for application rules.|Используйте формат app:program.exe для приложений.
Invalid subnet prefix.|Неверный префикс подсети.
Invalid exact hostname.|Неверное имя хоста.
Paste an Incy routing profile with a name and rule arrays.|Вставьте профиль Incy с именем и списками правил.
Only DNS over HTTPS is supported for profile DNS.|Поддерживается только DNS по HTTPS.
Unsupported route order or domain strategy.|Неподдерживаемый порядок правил или стратегия доменов.
Geo source must return HTTP 200 without redirects.|Источник геоданных должен вернуть HTTP 200 без перенаправлений.
Geo file exceeds 48 MiB.|Файл геоданных превышает 48 МиБ.
Geo files changed. Download them again in Routing.|Файлы изменены. Загрузите их заново в разделе маршрутизации.
Inverted IP groups are unsupported.|Обратные группы IP не поддерживаются.
No free local port.|Нет свободного локального порта.
Engine rejected this configuration.|Движок отклонил конфигурацию.
Server change could not be verified.|Не удалось подтвердить смену сервера.
Unsupported server configuration.|Неподдерживаемая конфигурация сервера.
Cannot initialize engine cleanup.|Не удалось настроить завершение движка.
Windows denied engine process management.|Windows запретила управление процессом движка.
Engine integrity check failed. Restore the original mihomo.exe.|Не удалось проверить целостность mihomo.exe. Восстановите файл из архива.
Automatic latency check in progress…|Идёт автоматическая проверка задержки…
Could not confirm engine shutdown. Check Task Manager.|Не удалось подтвердить остановку движка. Проверьте диспетчер задач.
Export|Экспорт
Applications|Приложения
Routing is disabled|Маршрутизация выключена
Traffic uses the selected VPN server unless an application rule overrides it.|Трафик идёт через выбранный VPN-сервер, кроме исключений в разделе «Приложения».
New profile|Новый профиль
Choose a running app|Выбрать процесс
Browse for EXE|Выбрать EXE
App rules|Правила приложений
App rules take priority over rules in Routing.|Правила приложений имеют приоритет над правилами маршрутизации.
No applications added|Приложения не добавлены
Other executables, including game launchers and helpers, follow normal routing until added separately.|Другие процессы, включая игры и вспомогательные программы, используют обычные правила. Их можно добавить отдельно.
Select an application|Выберите приложение
Filter processes|Поиск процесса
Choose one or more executable names. Shared Windows hosts are excluded.|Выберите один или несколько процессов. Общие службы Windows исключены.
Add|Добавить
Close|Закрыть
Copy JSON|Копировать JSON
Save file|Сохранить файл
Open file|Открыть файл
Export routing profile|Экспорт профиля
Includes routing, DNS and geo settings. Application profiles are separate.|Включены маршруты, DNS и геоданные. Профили приложений хранятся отдельно.
Paste a v2client or Incy JSON profile, or open a file. Review DNS and geo URLs before use.|Вставьте JSON из v2client или Incy либо откройте файл. Проверьте адреса DNS и геоданных.
Profile copied.|Профиль скопирован.
Profile saved.|Профиль сохранён.
Profile imported.|Профиль импортирован.
The selected profile will be deleted. Other profiles will stay intact.|Будет удалён выбранный профиль. Остальные профили сохранятся.
Choose a supported EXE. Shared Windows hosts cannot be added here.|Выберите подходящий EXE. Общие процессы Windows добавить нельзя.
Select a process first.|Сначала выберите процесс.
Invalid profile or file. Check its format and size.|Проверьте формат и размер файла профиля.
Changes apply after reconnecting.|Изменения вступят в силу после переподключения.
Select the route for new applications|Маршрут для новых приложений
Routing profile|Профиль маршрутизации
Delete profile|Удалить профиль
Test detection|Проверить
Checking…|Проверка…
Test passed. The engine recognized v2client.|Движок распознал v2client.
Could not verify EXE detection. Check permissions or choose a profile without app rules.|Не удалось распознать EXE. Проверьте права или выберите профиль без правил приложений.
Local EXE detection test|Локальная проверка распознавания EXE
Updates|Обновления
Automatically download, install and restart when disconnected|Загружать и устанавливать при отключённом VPN с перезапуском
Check for updates|Проверить обновления
Download and install|Скачать и установить
Restart and install|Установить и перезапустить
Stable releases from GitHub|Стабильные версии с GitHub
You have the latest version.|Установлена последняя версия.
Update available|Доступно обновление
Downloading and verifying…|Загрузка и проверка подписи…
Installing…|Установка…
Update installed.|Обновление установлено.
Ready. Installation waits for disconnection and idle controls.|Обновление готово. Установка начнётся после отключения VPN и завершения операций.
Save valid settings before installing.|Перед установкой исправьте ошибки в настройках.
Update verification failed. No files installed.|Не удалось проверить обновление. Установка отменена.
GitHub update unavailable. Check your connection and try again.|Обновление с GitHub недоступно. Проверьте соединение и повторите попытку.
Update failed. Check folder permissions and available space.|Ошибка установки. Проверьте права на папку и свободное место.
Built-in profile. Choose Duplicate to edit a copy.|Встроенный профиль. Чтобы изменить правила, создайте копию.
Add EXE rules under Applications.|Добавляйте правила EXE в разделе «Приложения».
Application rules are disabled|Правила приложений отключены
Apps follow Routing. Choose New to set rules for individual apps.|Действуют общие правила маршрутизации. Создайте профиль для отдельных приложений.
Enter a unique application profile name.|Укажите уникальное имя профиля приложений.
Delete this application profile?|Удалить этот профиль приложений?
App rules imported separately. Select them in Applications.|Правила EXE импортированы отдельно. Выберите их в разделе «Приложения».
Manual|Отдельные ссылки
Subscription|Подписка
Skipped|Пропущено
Connection removed.|Подключение удалено.
Connection|Подключение
Disabled|Отключено
Default Russia|Россия по умолчанию
In use|Сейчас
Reconnect to apply|Переподключитесь для применения
More actions|Другие действия
Duplicate profile|Копия профиля
Rename profile|Переименовать профиль
Start v2client at sign-in|Запускать v2client при входе в систему
AsIs|Без разрешения имён
IPIfNonMatch|Если домен не совпал
IPOnDemand|По запросу
Resize Input field|Изменить высоту поля ввода
Resize Block field|Изменить высоту поля блокировки
Resize Tunnel field|Изменить высоту поля VPN
Resize Direct field|Изменить высоту поля прямых подключений
Resize Hosts field|Изменить высоту поля замены адресов
Close the previous VPN client before starting v2client.|Закройте предыдущий VPN-клиент перед запуском v2client.
Check folder permissions and use the Windows account that saved these settings.|Проверьте права на запись и войдите в учётную запись Windows, в которой сохранены настройки.
Profile name|Имя профиля
Install service|Установить службу
Remove service|Удалить службу
Service installed. Clear Run this program as an administrator in Compatibility and restart normally.|Служба установлена. Снимите флажок «Запускать эту программу от имени администратора» в разделе «Совместимость» и перезапустите клиент.
Service mode is ready. TUN can connect without an administrator prompt.|Служба работает. Для подключения TUN больше не нужно подтверждение администратора.
The TUN service is stopped. Start it to connect without elevating the client.|Служба TUN остановлена. Запустите её, чтобы подключаться без повышения прав клиента.
Update service|Обновить службу
Disconnecting…|Отключение…
Start service|Запустить службу
The TUN service belongs to another installation or Windows account.|Служба TUN принадлежит другой установке или учётной записи Windows.
Update the preview service once to use the new TUN controls.|Чтобы использовать новую версию TUN, обновите службу предрелиза.
Update and restart the TUN service? This will disconnect any active service session.|Обновить и перезапустить службу TUN? Текущее подключение через службу будет прервано.
Start the TUN service?|Запустить службу TUN?
TUN service is ready.|Служба TUN готова к работе.
Check the TUN service in Settings.|Проверьте состояние службы TUN в настройках.
Rules match the executable name. Use TUN for apps that ignore the system proxy.|Правила действуют по имени EXE. Для приложений, которые игнорируют системный прокси, используйте TUN.
Install the TUN service once to connect without running v2client as administrator.|Установите службу TUN один раз, чтобы подключаться без запуска v2client от имени администратора.
Install the Windows service for this account? It starts with Windows and runs Mihomo only during a TUN session.|Установить службу Windows для этой учётной записи? Служба запускается вместе с Windows и включает Mihomo только на время подключения TUN.
Remove the TUN service? Future TUN sessions will require administrator rights.|Удалить службу TUN? Для следующих подключений TUN потребуются права администратора.
Service setup cancelled.|Изменение службы отменено.
TUN service installed.|Служба TUN установлена.
TUN service removed.|Служба TUN удалена.
Could not change the TUN service. Use the same Windows administrator account.|Не удалось изменить службу TUN. Подтвердите действие в той же учётной записи администратора Windows.
Install the TUN service or restart as administrator.|Установите службу TUN или перезапустите клиент от имени администратора.
Could not start TUN service mode. Check the service, server and routing settings.|Не удалось подключиться через службу TUN. Проверьте службу, сервер и настройки маршрутизации.
Current server changed or disappeared. This session stays connected until you switch or disconnect.|Текущий сервер изменён или удалён. Соединение сохранится до смены сервера или отключения.
Connection saved. Your current session is unchanged.|Подключение сохранено. Текущий сеанс продолжается.
Disconnect first to use a new or changed server.|Чтобы выбрать новый или изменённый сервер, сначала отключитесь от VPN.
Remove this connection? The current session will continue until you disconnect.|Удалить подключение? Текущий сеанс продолжится до отключения VPN.
Removed connection|Удалённое подключение
Connection removed. The session will continue until you disconnect.|Подключение удалено. Сеанс продолжится до отключения VPN.
";
}
