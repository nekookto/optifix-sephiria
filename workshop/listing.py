"""Workshop title and description in every language Sephiria supports.

Run: python workshop/listing.py
- writes info.title / info.description language maps into package/metadata.json (plain text: the
  in-game mod panel shows it as-is, and Steam uses the en-US text when the mod is uploaded)
- writes workshop/description/<lang>/title.txt and description.txt in Steam BBCode, for the Workshop page and for Steam's
  per-language description fields (Workshop item page > Edit title & description > language)
"""
import json
from pathlib import Path

root = Path(__file__).resolve().parent
package = root.parent / "package"

TEXT = {
"en-US": dict(
 title="OptiFix - Power Saving and Heat Reduction!",
 intro="Sephiria looks simple, but it makes your CPU and GPU work far harder than they need to, so your PC runs hot, fans get loud and power use climbs. OptiFix cuts out the wasted work the game does every frame, so it uses less power and runs cooler and quieter, without lowering your frame rate.",
 h_what="What it does",
 what=[
  ("Render resolution", "draws the game world at 50% by default and scales it back up with sharp, pixel-perfect filtering. The pixel art keeps all its detail and the UI stays at full resolution. 25% gives the lowest power use."),
  ("Screen effects only while visible", "the game runs two full-screen effect passes (glitch and distortion) every frame, even when nothing is showing. Now they only run while an effect is on screen."),
  ("HDR rendering off", "lowers the game's internal colour precision. This is not HDR monitor output, so your display settings are not affected."),
  ("Fewer worker threads", "Unity starts a worker thread for almost every CPU thread, but this game's background jobs are tiny. Using 4 lets idle cores sleep."),
  ("Solo network skip", "when you play alone, the game packs up network updates, sends them to itself and ignores them. The mod skips that send, and stops as soon as someone joins."),
  ("Background FPS and frame cap", "drops to 15 FPS while the game window is in the background (never below 30 in multiplayer). There is also an optional frame rate cap that works even with VSync on."),
 ],
 measured="Measured on an RTX 3060 laptop at 3440×1440 and 100 FPS: GPU power fell from 44 W to 30 W at 50% render resolution. Results depend on your hardware.",
 h_notes="Good to know",
 notes=[
  "Settings are in the game's Options, on the OptiFix page. Changes apply instantly.",
  "No game files are changed. Everything is applied while the game runs and undone when you disable the mod.",
  "Only you need it. Friends can join you without installing it.",
 ]),
"ko-KR": dict(
 title="OptiFix - 전력 절약과 발열 감소!",
 intro="세피리아는 단순해 보이지만 필요 이상으로 CPU와 GPU를 많이 사용해서, PC가 뜨거워지고 팬 소음과 전력 소모가 커집니다. OptiFix는 게임이 매 프레임 낭비하는 작업을 줄여서, 프레임 레이트는 그대로 두고 전력을 덜 쓰면서 더 시원하고 조용하게 돌아가게 해줍니다.",
 h_what="기능",
 what=[
  ("렌더링 해상도", "기본적으로 게임 화면을 50%로 그린 뒤 선명한 픽셀 단위 필터로 다시 확대합니다. 픽셀 아트의 디테일은 그대로이고 UI는 원래 해상도로 표시됩니다. 전력 소모를 최대한 줄이고 싶다면 25%도 있습니다."),
  ("화면 효과는 보일 때만", "게임은 아무 효과도 보이지 않을 때도 매 프레임 전체 화면 효과 2개(글리치, 왜곡)를 처리합니다. 이제 효과가 실제로 화면에 나올 때만 처리합니다."),
  ("HDR 렌더링 끄기", "게임 내부의 색 정밀도를 낮춥니다. HDR 모니터 출력과는 관계없으므로 디스플레이 설정에는 영향이 없습니다."),
  ("작업 스레드 줄이기", "Unity는 거의 모든 CPU 스레드마다 작업 스레드를 만들지만, 이 게임의 백그라운드 작업은 아주 작습니다. 4개만 쓰면 쉬는 코어가 절전 상태로 들어갈 수 있습니다."),
  ("솔로 네트워크 생략", "혼자 플레이할 때 게임은 네트워크 업데이트를 만들어 자기 자신에게 보낸 뒤 무시합니다. 모드는 이 전송을 생략하고, 누군가 참가하면 바로 원래대로 돌아갑니다."),
  ("백그라운드 FPS와 프레임 제한", "게임 창이 백그라운드에 있으면 15 FPS로 낮춥니다(멀티플레이에서는 30 미만으로 내려가지 않음). 수직 동기화를 켠 상태에서도 작동하는 프레임 제한도 선택할 수 있습니다."),
 ],
 measured="RTX 3060 노트북, 3440×1440, 100 FPS에서 측정: 렌더링 해상도 50%에서 GPU 전력이 44 W에서 30 W로 줄었습니다. 결과는 하드웨어에 따라 다릅니다.",
 h_notes="참고",
 notes=[
  "설정은 게임 옵션의 OptiFix 페이지에 있습니다. 변경 사항은 바로 적용됩니다.",
  "게임 파일은 바꾸지 않습니다. 모든 설정은 게임 실행 중에 적용되고 모드를 끄면 되돌아갑니다.",
  "나만 설치하면 됩니다. 친구는 설치하지 않아도 같이 플레이할 수 있습니다.",
 ]),
"ja-JP": dict(
 title="OptiFix - 省電力＆発熱低減！",
 intro="セフィリアはシンプルな見た目ですが、CPUとGPUを必要以上に働かせるため、PCが熱くなり、ファンの音や消費電力が大きくなります。OptiFixはゲームが毎フレーム行っている無駄な処理を省き、フレームレートはそのままに、消費電力を抑えて、より涼しく静かに動くようにします。",
 h_what="機能",
 what=[
  ("描画解像度", "初期設定ではゲーム画面を50%で描画し、ドットがくっきり残るフィルターで拡大します。ドット絵のディテールはそのままで、UIは元の解像度で表示されます。消費電力を最小限にしたい場合は25%もあります。"),
  ("画面エフェクトは表示中のみ", "ゲームは何も表示されていないときでも、全画面エフェクト2つ（グリッチと歪み）を毎フレーム処理しています。エフェクトが実際に表示されているときだけ処理するようにしました。"),
  ("HDRレンダリングをオフ", "ゲーム内部の色精度を下げます。HDRモニター出力とは関係ないので、ディスプレイ設定には影響しません。"),
  ("ワーカースレッドを削減", "UnityはほぼすべてのCPUスレッドにワーカースレッドを作りますが、このゲームのバックグラウンド処理はごくわずかです。4つにすると、空いたコアが省電力状態に入れます。"),
  ("ソロ時の通信処理を省略", "1人で遊ぶとき、ゲームは通信の更新データを作って自分自身に送り、そのまま捨てています。MODはこの送信を省略し、誰かが参加するとすぐ元に戻します。"),
  ("バックグラウンドFPSとフレームレート上限", "ゲームウィンドウがバックグラウンドのときは15 FPSに下げます（マルチプレイでは30未満にはしません）。垂直同期オンでも効くフレームレート上限も選べます。"),
 ],
 measured="RTX 3060搭載ノートPC、3440×1440、100 FPSで計測：描画解像度50%でGPU電力が44 Wから30 Wに下がりました。結果はハードウェアによって異なります。",
 h_notes="補足",
 notes=[
  "設定はゲームのオプション内の「OptiFix」ページにあります。変更はすぐに反映されます。",
  "ゲームファイルは変更しません。すべてゲーム実行中に適用され、MODを無効にすると元に戻ります。",
  "導入が必要なのは自分だけです。フレンドは導入しなくても一緒に遊べます。",
 ]),
"zh-CN": dict(
 title="OptiFix - 省电降温！",
 intro="Sephiria 看起来很简单，却让 CPU 和 GPU 做了远超需要的工作，导致电脑发热、风扇噪音大、功耗上升。OptiFix 去掉游戏每一帧中的无用工作，在不降低帧率的前提下降低功耗，让游戏运行得更凉快、更安静。",
 h_what="功能",
 what=[
  ("渲染分辨率", "默认以 50% 绘制游戏画面，再用锐利的像素级滤镜放大。像素画的细节完整保留，界面仍为全分辨率。另有 25% 可将功耗降到最低。"),
  ("屏幕特效仅在显示时运行", "游戏即使没有任何特效显示，每帧也会运行两个全屏特效（故障和扭曲）。现在只在特效真正出现在屏幕上时运行。"),
  ("关闭 HDR 渲染", "降低游戏内部的色彩精度。这与 HDR 显示器输出无关，不影响你的显示设置。"),
  ("减少工作线程", "Unity 几乎会为每个 CPU 线程创建一个工作线程，但本游戏的后台任务非常小。使用 4 个线程可以让空闲核心进入节能状态。"),
  ("单人模式跳过网络发送", "单人游戏时，游戏会打包网络更新发给自己，然后直接丢弃。模组跳过这次发送，一旦有人加入就立即恢复。"),
  ("后台帧率与帧率上限", "游戏窗口在后台时降至 15 FPS（多人游戏中不低于 30）。还提供可选的帧率上限，开启垂直同步时同样有效。"),
 ],
 measured="测试环境：RTX 3060 笔记本，3440×1440，100 FPS。渲染分辨率 50% 时 GPU 功耗从 44 W 降至 30 W。实际效果因硬件而异。",
 h_notes="须知",
 notes=[
  "设置位于游戏选项中的“OptiFix”页面，修改立即生效。",
  "不修改任何游戏文件。所有设置在游戏运行时应用，禁用模组后即恢复。",
  "只需你自己安装，好友无需安装即可与你联机。",
 ]),
"zh-TW": dict(
 title="OptiFix - 省電降溫！",
 intro="Sephiria 看起來很簡單，卻讓 CPU 和 GPU 做了遠超需要的工作，導致電腦發熱、風扇噪音大、耗電增加。OptiFix 去除遊戲每一幀中的多餘工作，在不降低幀率的前提下降低耗電，讓遊戲執行得更涼、更安靜。",
 h_what="功能",
 what=[
  ("渲染解析度", "預設以 50% 繪製遊戲畫面，再用銳利的像素級濾鏡放大。像素畫的細節完整保留，介面仍為全解析度。另有 25% 可將耗電降到最低。"),
  ("畫面特效僅在顯示時執行", "遊戲即使沒有任何特效顯示，每幀也會執行兩個全螢幕特效（故障與扭曲）。現在只在特效真正出現在畫面上時執行。"),
  ("關閉 HDR 渲染", "降低遊戲內部的色彩精度。這與 HDR 螢幕輸出無關，不影響你的顯示設定。"),
  ("減少工作執行緒", "Unity 幾乎會為每個 CPU 執行緒建立一個工作執行緒，但本遊戲的背景工作非常小。使用 4 個執行緒可以讓閒置核心進入省電狀態。"),
  ("單人模式略過網路傳送", "單人遊戲時，遊戲會打包網路更新傳給自己，然後直接丟棄。模組略過這次傳送，一旦有人加入就立即恢復。"),
  ("背景幀率與幀率上限", "遊戲視窗在背景時降至 15 FPS（多人遊戲中不低於 30）。另提供可選的幀率上限，開啟垂直同步時同樣有效。"),
 ],
 measured="測試環境：RTX 3060 筆電，3440×1440，100 FPS。渲染解析度 50% 時 GPU 功耗從 44 W 降至 30 W。實際效果因硬體而異。",
 h_notes="須知",
 notes=[
  "設定位於遊戲選項中的「OptiFix」頁面，修改立即生效。",
  "不修改任何遊戲檔案。所有設定在遊戲執行時套用，停用模組後即恢復。",
  "只需你自己安裝，好友不必安裝也能與你連線。",
 ]),
"de-DE": dict(
 title="OptiFix - Strom sparen und Hitze reduzieren!",
 intro="Sephiria sieht schlicht aus, lässt CPU und Grafikkarte aber deutlich mehr arbeiten als nötig. Der PC wird warm, die Lüfter werden laut und der Stromverbrauch steigt. OptiFix streicht die überflüssige Arbeit, die das Spiel in jedem Frame erledigt. So braucht es weniger Strom und läuft kühler und leiser, ohne dass deine Bildrate sinkt.",
 h_what="Was die Mod macht",
 what=[
  ("Renderauflösung", "zeichnet die Spielwelt standardmäßig mit 50 % und skaliert sie mit scharfer, pixelgenauer Filterung wieder hoch. Die Pixelgrafik behält alle Details, die Oberfläche bleibt in voller Auflösung. Für den geringsten Stromverbrauch gibt es 25 %."),
  ("Bildschirmeffekte nur wenn sichtbar", "das Spiel berechnet in jedem Frame zwei Vollbild-Effekte (Glitch und Verzerrung), auch wenn gar nichts zu sehen ist. Jetzt laufen sie nur, während ein Effekt tatsächlich angezeigt wird."),
  ("HDR-Rendering aus", "senkt die interne Farbgenauigkeit des Spiels. Das ist nicht die HDR-Ausgabe an den Monitor, deine Anzeigeeinstellungen bleiben also unberührt."),
  ("Weniger Worker-Threads", "Unity startet fast für jeden CPU-Thread einen Worker-Thread, die Hintergrundaufgaben dieses Spiels sind aber winzig. Mit 4 Threads können ungenutzte Kerne schlafen."),
  ("Netzwerk-Abkürzung im Solospiel", "allein verpackt das Spiel Netzwerk-Updates, schickt sie an sich selbst und verwirft sie. Die Mod überspringt diesen Versand und hört damit auf, sobald jemand beitritt."),
  ("Hintergrund-FPS und FPS-Limit", "senkt die Bildrate auf 15 FPS, solange das Spielfenster im Hintergrund ist (im Mehrspieler nie unter 30). Dazu gibt es ein optionales FPS-Limit, das auch mit VSync funktioniert."),
 ],
 measured="Gemessen auf einem RTX-3060-Laptop bei 3440×1440 und 100 FPS: Bei 50 % Renderauflösung sank die GPU-Leistungsaufnahme von 44 W auf 30 W. Die Ergebnisse hängen von deiner Hardware ab.",
 h_notes="Gut zu wissen",
 notes=[
  "Die Einstellungen findest du in den Spieloptionen auf der Seite „OptiFix“. Änderungen wirken sofort.",
  "Es werden keine Spieldateien verändert. Alles wird zur Laufzeit angewendet und beim Deaktivieren der Mod rückgängig gemacht.",
  "Nur du brauchst die Mod. Freunde können ohne sie beitreten.",
 ]),
"fr-FR": dict(
 title="OptiFix - Économie d'énergie et moins de chaleur !",
 intro="Sephiria a l'air simple, mais il fait travailler votre processeur et votre carte graphique bien plus que nécessaire : le PC chauffe, les ventilateurs font du bruit et la consommation grimpe. OptiFix supprime le travail inutile que le jeu effectue à chaque image : il consomme moins et tourne plus frais et plus silencieux, sans baisser votre fréquence d'images.",
 h_what="Ce que fait le mod",
 what=[
  ("Résolution de rendu", "dessine le monde du jeu à 50 % par défaut puis l'agrandit avec un filtrage net, au pixel près. Le pixel art garde tous ses détails et l'interface reste en pleine résolution. 25 % est disponible pour consommer le moins possible."),
  ("Effets d'écran seulement s'ils sont visibles", "le jeu calcule deux effets plein écran (glitch et distorsion) à chaque image, même quand rien n'est affiché. Ils ne tournent désormais que lorsqu'un effet est réellement à l'écran."),
  ("Rendu HDR désactivé", "réduit la précision interne des couleurs du jeu. Ce n'est pas la sortie HDR vers l'écran : vos réglages d'affichage ne changent pas."),
  ("Moins de threads de travail", "Unity crée un thread de travail pour presque chaque thread du processeur, mais les tâches de fond de ce jeu sont minuscules. Avec 4, les cœurs inutilisés peuvent se mettre en veille."),
  ("Réseau allégé en solo", "en solo, le jeu prépare des mises à jour réseau, se les envoie à lui-même puis les ignore. Le mod saute cet envoi et s'arrête dès que quelqu'un vous rejoint."),
  ("FPS en arrière-plan et limite de FPS", "descend à 15 FPS quand la fenêtre du jeu est en arrière-plan (jamais sous 30 en multijoueur). Une limite de FPS optionnelle fonctionne même avec la synchro verticale."),
 ],
 measured="Mesuré sur un portable RTX 3060 en 3440×1440 à 100 FPS : à 50 % de résolution de rendu, la consommation du GPU est passée de 44 W à 30 W. Les résultats dépendent de votre matériel.",
 h_notes="Bon à savoir",
 notes=[
  "Les réglages se trouvent dans les options du jeu, sur la page « OptiFix ». Les changements s'appliquent immédiatement.",
  "Aucun fichier du jeu n'est modifié. Tout est appliqué pendant que le jeu tourne et annulé quand vous désactivez le mod.",
  "Vous seul en avez besoin. Vos amis peuvent vous rejoindre sans l'installer.",
 ]),
"es-ES": dict(
 title="OptiFix - ¡Ahorro de energía y menos calor!",
 intro="Sephiria parece sencillo, pero hace trabajar a tu CPU y tu GPU mucho más de lo necesario: el PC se calienta, los ventiladores hacen ruido y el consumo sube. OptiFix elimina el trabajo inútil que hace el juego en cada fotograma, para que consuma menos y funcione más fresco y silencioso, sin bajar tus FPS.",
 h_what="Qué hace",
 what=[
  ("Resolución de render", "dibuja el mundo del juego al 50 % por defecto y lo vuelve a escalar con un filtrado nítido, píxel a píxel. El pixel art conserva todo su detalle y la interfaz sigue a resolución completa. Hay un 25 % para el consumo mínimo."),
  ("Efectos de pantalla solo si se ven", "el juego procesa dos efectos a pantalla completa (glitch y distorsión) en cada fotograma, aunque no se vea nada. Ahora solo se procesan mientras un efecto está en pantalla."),
  ("Render HDR desactivado", "reduce la precisión interna del color del juego. No es la salida HDR al monitor, así que tu configuración de pantalla no cambia."),
  ("Menos hilos de trabajo", "Unity crea un hilo de trabajo por casi cada hilo de la CPU, pero las tareas de fondo de este juego son mínimas. Con 4, los núcleos libres pueden dormir."),
  ("Atajo de red en solitario", "cuando juegas solo, el juego empaqueta actualizaciones de red, se las envía a sí mismo y las ignora. El mod se salta ese envío y lo deja de hacer en cuanto alguien se une."),
  ("FPS en segundo plano y límite de FPS", "baja a 15 FPS mientras la ventana del juego está en segundo plano (nunca por debajo de 30 en multijugador). También hay un límite de FPS opcional que funciona incluso con VSync."),
 ],
 measured="Medido en un portátil con RTX 3060 a 3440×1440 y 100 FPS: con la resolución de render al 50 %, el consumo de la GPU bajó de 44 W a 30 W. Los resultados dependen de tu hardware.",
 h_notes="A tener en cuenta",
 notes=[
  "Los ajustes están en las opciones del juego, en la página «OptiFix». Los cambios se aplican al instante.",
  "No se modifica ningún archivo del juego. Todo se aplica mientras el juego está en marcha y se deshace al desactivar el mod.",
  "Solo lo necesitas tú. Tus amigos pueden unirse sin instalarlo.",
 ]),
"it-IT": dict(
 title="OptiFix - Risparmio energetico e meno calore!",
 intro="Sephiria sembra semplice, ma fa lavorare CPU e GPU molto più del necessario: il PC si scalda, le ventole si fanno sentire e i consumi salgono. OptiFix elimina il lavoro inutile che il gioco svolge a ogni fotogramma: consuma meno e gira più fresco e silenzioso, senza abbassare il frame rate.",
 h_what="Cosa fa",
 what=[
  ("Risoluzione di rendering", "disegna il mondo di gioco al 50% per impostazione predefinita e lo riscala con un filtro nitido, perfetto al pixel. La pixel art mantiene tutti i dettagli e l'interfaccia resta a piena risoluzione. Per il consumo minimo c'è il 25%."),
  ("Effetti schermo solo se visibili", "il gioco elabora due effetti a schermo intero (glitch e distorsione) a ogni fotogramma, anche quando non si vede nulla. Ora vengono elaborati solo mentre un effetto è davvero sullo schermo."),
  ("Rendering HDR disattivato", "riduce la precisione interna dei colori del gioco. Non riguarda l'uscita HDR verso il monitor, quindi le impostazioni dello schermo non cambiano."),
  ("Meno thread di lavoro", "Unity crea un thread di lavoro per quasi ogni thread della CPU, ma le attività in background di questo gioco sono minime. Con 4, i core inattivi possono riposare."),
  ("Rete alleggerita in solitario", "quando giochi da solo, il gioco prepara aggiornamenti di rete, li invia a se stesso e li ignora. La mod salta questo invio e smette non appena qualcuno si unisce."),
  ("FPS in background e limite FPS", "scende a 15 FPS quando la finestra del gioco è in background (mai sotto 30 in multigiocatore). C'è anche un limite FPS opzionale che funziona perfino con il VSync attivo."),
 ],
 measured="Misurato su un portatile con RTX 3060 a 3440×1440 e 100 FPS: con la risoluzione di rendering al 50% il consumo della GPU è sceso da 44 W a 30 W. I risultati dipendono dal tuo hardware.",
 h_notes="Da sapere",
 notes=[
  "Le impostazioni sono nelle opzioni del gioco, nella pagina \"OptiFix\". Le modifiche si applicano subito.",
  "Nessun file di gioco viene modificato. Tutto viene applicato mentre il gioco è in esecuzione e annullato quando disattivi la mod.",
  "Serve solo a te. Gli amici possono unirsi senza installarla.",
 ]),
"pl-PL": dict(
 title="OptiFix - Oszczędzanie energii i mniej ciepła!",
 intro="Sephiria wygląda prosto, ale obciąża procesor i kartę graficzną znacznie bardziej, niż to potrzebne: komputer się nagrzewa, wentylatory hałasują, a pobór energii rośnie. OptiFix usuwa zbędną pracę, którą gra wykonuje w każdej klatce, więc zużywa mniej energii i działa chłodniej i ciszej, bez obniżania liczby klatek.",
 h_what="Co robi",
 what=[
  ("Rozdzielczość renderu", "domyślnie rysuje świat gry w 50% i powiększa go ostrym filtrem co do piksela. Pixel art zachowuje wszystkie szczegóły, a interfejs pozostaje w pełnej rozdzielczości. Dla najniższego poboru energii jest opcja 25%."),
  ("Efekty ekranu tylko gdy widoczne", "gra w każdej klatce przetwarza dwa pełnoekranowe efekty (glitch i zniekształcenie), nawet gdy nic nie widać. Teraz działają tylko wtedy, gdy efekt faktycznie jest na ekranie."),
  ("Wyłączony render HDR", "obniża wewnętrzną precyzję kolorów gry. To nie jest wyjście HDR na monitor, więc ustawienia ekranu się nie zmieniają."),
  ("Mniej wątków roboczych", "Unity tworzy wątek roboczy niemal dla każdego wątku procesora, a zadania w tle tej gry są drobne. Przy 4 wątkach wolne rdzenie mogą zasnąć."),
  ("Skrót sieciowy w grze solo", "grając samemu, gra pakuje aktualizacje sieciowe, wysyła je sama do siebie i je ignoruje. Mod pomija to wysyłanie i przestaje, gdy tylko ktoś dołączy."),
  ("FPS w tle i limit FPS", "obniża liczbę klatek do 15 FPS, gdy okno gry jest w tle (w trybie wieloosobowym nigdy poniżej 30). Jest też opcjonalny limit FPS, który działa nawet z włączoną synchronizacją pionową."),
 ],
 measured="Zmierzone na laptopie z RTX 3060 w 3440×1440 przy 100 FPS: przy rozdzielczości renderu 50% pobór mocy GPU spadł z 44 W do 30 W. Wyniki zależą od sprzętu.",
 h_notes="Warto wiedzieć",
 notes=[
  "Ustawienia znajdziesz w opcjach gry, na stronie „OptiFix”. Zmiany działają od razu.",
  "Żadne pliki gry nie są zmieniane. Wszystko działa w trakcie gry i zostaje cofnięte po wyłączeniu moda.",
  "Potrzebujesz go tylko ty. Znajomi mogą dołączyć bez instalowania.",
 ]),
"pt-BR": dict(
 title="OptiFix - Economia de energia e menos calor!",
 intro="Sephiria parece simples, mas faz a CPU e a GPU trabalharem muito mais do que o necessário: o PC esquenta, as ventoinhas fazem barulho e o consumo de energia sobe. O OptiFix corta o trabalho desnecessário que o jogo faz a cada quadro, para ele gastar menos energia e rodar mais frio e silencioso, sem baixar sua taxa de quadros.",
 h_what="O que faz",
 what=[
  ("Resolução de render", "desenha o mundo do jogo em 50% por padrão e amplia de volta com um filtro nítido, perfeito no pixel. A pixel art mantém todos os detalhes e a interface continua em resolução total. Há 25% para o menor consumo possível."),
  ("Efeitos de tela só quando visíveis", "o jogo processa dois efeitos de tela cheia (glitch e distorção) a cada quadro, mesmo quando nada aparece. Agora eles só rodam enquanto um efeito está de fato na tela."),
  ("Render HDR desativado", "reduz a precisão interna de cores do jogo. Não é a saída HDR para o monitor, então suas configurações de tela não mudam."),
  ("Menos threads de trabalho", "a Unity cria uma thread de trabalho para quase cada thread da CPU, mas as tarefas em segundo plano deste jogo são mínimas. Com 4, os núcleos ociosos podem descansar."),
  ("Atalho de rede no solo", "quando você joga sozinho, o jogo empacota atualizações de rede, envia para si mesmo e as ignora. O mod pula esse envio e para assim que alguém entra."),
  ("FPS em segundo plano e limite de FPS", "cai para 15 FPS enquanto a janela do jogo está em segundo plano (nunca abaixo de 30 no multijogador). Há também um limite de FPS opcional que funciona até com o VSync ligado."),
 ],
 measured="Medido em um notebook com RTX 3060 em 3440×1440 a 100 FPS: com a resolução de render em 50%, o consumo da GPU caiu de 44 W para 30 W. Os resultados dependem do seu hardware.",
 h_notes="Bom saber",
 notes=[
  "As configurações ficam nas opções do jogo, na página \"OptiFix\". As mudanças valem na hora.",
  "Nenhum arquivo do jogo é alterado. Tudo é aplicado enquanto o jogo roda e desfeito quando você desativa o mod.",
  "Só você precisa dele. Seus amigos podem entrar sem instalar.",
 ]),
"ru-RU": dict(
 title="OptiFix - Энергосбережение и меньше нагрева!",
 intro="Sephiria выглядит простой, но нагружает процессор и видеокарту гораздо сильнее, чем нужно: компьютер греется, вентиляторы шумят, энергопотребление растёт. OptiFix убирает лишнюю работу, которую игра выполняет в каждом кадре: она потребляет меньше энергии, меньше греется и работает тише, а частота кадров не падает.",
 h_what="Что делает мод",
 what=[
  ("Разрешение рендера", "по умолчанию рисует игровой мир в 50% и увеличивает его обратно чётким попиксельным фильтром. Пиксель-арт сохраняет все детали, а интерфейс остаётся в полном разрешении. Для минимального энергопотребления есть 25%."),
  ("Экранные эффекты только когда видны", "игра в каждом кадре обрабатывает два полноэкранных эффекта (глитч и искажение), даже когда ничего не видно. Теперь они работают, только пока эффект действительно на экране."),
  ("HDR-рендеринг выключен", "снижает внутреннюю точность цвета в игре. Это не HDR-вывод на монитор, поэтому настройки экрана не меняются."),
  ("Меньше рабочих потоков", "Unity создаёт рабочий поток почти на каждый поток процессора, а фоновые задачи этой игры крошечные. С 4 потоками простаивающие ядра могут засыпать."),
  ("Пропуск сети в одиночной игре", "в одиночной игре игра упаковывает сетевые обновления, отправляет их самой себе и выбрасывает. Мод пропускает эту отправку и прекращает, как только кто-то подключается."),
  ("FPS в фоне и лимит FPS", "снижает частоту до 15 FPS, когда окно игры в фоне (в мультиплеере не ниже 30). Есть и необязательный лимит FPS, который работает даже с включённой вертикальной синхронизацией."),
 ],
 measured="Замер на ноутбуке с RTX 3060, 3440×1440, 100 FPS: при разрешении рендера 50% потребление видеокарты снизилось с 44 Вт до 30 Вт. Результаты зависят от вашего железа.",
 h_notes="Полезно знать",
 notes=[
  "Настройки находятся в параметрах игры, на странице «OptiFix». Изменения применяются сразу.",
  "Файлы игры не изменяются. Всё применяется во время работы игры и отменяется при отключении мода.",
  "Мод нужен только вам. Друзья могут подключаться без него.",
 ]),
"sv-SE": dict(
 title="OptiFix - Spara ström och minska värmen!",
 intro="Sephiria ser enkelt ut, men låter processorn och grafikkortet jobba mycket mer än nödvändigt: datorn blir varm, fläktarna låter och strömförbrukningen ökar. OptiFix tar bort onödigt arbete som spelet gör varje bildruta, så att det drar mindre ström och går svalare och tystare, utan att sänka bildfrekvensen.",
 h_what="Vad det gör",
 what=[
  ("Renderupplösning", "ritar spelvärlden i 50 % som standard och skalar upp den igen med skarp, pixelperfekt filtrering. Pixelgrafiken behåller alla detaljer och gränssnittet visas i full upplösning. 25 % finns för lägsta möjliga strömförbrukning."),
  ("Skärmeffekter bara när de syns", "spelet beräknar två helskärmseffekter (glitch och förvrängning) varje bildruta, även när inget syns. Nu körs de bara medan en effekt faktiskt visas."),
  ("HDR-rendering av", "sänker spelets interna färgprecision. Det är inte HDR-utgång till skärmen, så dina skärminställningar påverkas inte."),
  ("Färre arbetstrådar", "Unity startar en arbetstråd för nästan varje CPU-tråd, men spelets bakgrundsjobb är pyttesmå. Med 4 kan lediga kärnor gå i viloläge."),
  ("Nätverksgenväg i solospel", "när du spelar ensam paketerar spelet nätverksuppdateringar, skickar dem till sig självt och ignorerar dem. Moddet hoppar över det och slutar så fort någon ansluter."),
  ("FPS i bakgrunden och FPS-gräns", "sänker till 15 FPS medan spelfönstret ligger i bakgrunden (aldrig under 30 i flerspelarläge). Det finns också en valfri FPS-gräns som fungerar även med VSync på."),
 ],
 measured="Uppmätt på en bärbar dator med RTX 3060 i 3440×1440 och 100 FPS: med 50 % renderupplösning sjönk grafikkortets effekt från 44 W till 30 W. Resultatet beror på din hårdvara.",
 h_notes="Bra att veta",
 notes=[
  "Inställningarna finns i spelets alternativ, på sidan ”OptiFix”. Ändringar gäller direkt.",
  "Inga spelfiler ändras. Allt tillämpas medan spelet körs och återställs när du stänger av moddet.",
  "Bara du behöver det. Vänner kan ansluta utan att installera det.",
 ]),
"th-TH": dict(
 title="OptiFix - ประหยัดพลังงานและลดความร้อน!",
 intro="Sephiria ดูเป็นเกมเรียบง่าย แต่กลับใช้งาน CPU และ GPU หนักเกินจำเป็น ทำให้เครื่องร้อน พัดลมเสียงดัง และกินไฟมากขึ้น OptiFix ตัดงานที่ไม่จำเป็นที่เกมทำในทุกเฟรม ให้ใช้พลังงานน้อยลง เครื่องเย็นลงและเงียบลง โดยไม่ลดอัตราเฟรม",
 h_what="ม็อดนี้ทำอะไร",
 what=[
  ("ความละเอียดเรนเดอร์", "ค่าเริ่มต้นจะวาดโลกในเกมที่ 50% แล้วขยายกลับด้วยฟิลเตอร์คมชัดระดับพิกเซล ภาพพิกเซลอาร์ตยังคงรายละเอียดครบ และ UI ยังแสดงที่ความละเอียดเต็ม มีตัวเลือก 25% สำหรับการใช้พลังงานต่ำที่สุด"),
  ("เอฟเฟกต์หน้าจอเฉพาะตอนแสดง", "เกมประมวลผลเอฟเฟกต์เต็มจอสองแบบ (กลิตช์และภาพบิดเบี้ยว) ทุกเฟรม แม้ไม่มีอะไรแสดงอยู่ ตอนนี้จะทำงานเฉพาะตอนที่เอฟเฟกต์ปรากฏบนจอจริง ๆ"),
  ("ปิดการเรนเดอร์ HDR", "ลดความแม่นยำของสีภายในเกม ไม่เกี่ยวกับการแสดงผล HDR บนจอ การตั้งค่าหน้าจอของคุณจึงไม่เปลี่ยน"),
  ("ลดจำนวนเธรดทำงาน", "Unity สร้างเธรดทำงานเกือบเท่าจำนวนเธรดของ CPU แต่งานเบื้องหลังของเกมนี้เล็กมาก การใช้ 4 เธรดทำให้คอร์ที่ว่างได้พัก"),
  ("ข้ามการส่งเครือข่ายเมื่อเล่นคนเดียว", "เมื่อเล่นคนเดียว เกมจะแพ็กข้อมูลเครือข่ายส่งให้ตัวเองแล้วทิ้งไป ม็อดจะข้ามการส่งนี้ และหยุดทันทีเมื่อมีคนเข้าร่วม"),
  ("FPS เบื้องหลังและจำกัด FPS", "ลดเหลือ 15 FPS เมื่อหน้าต่างเกมอยู่เบื้องหลัง (ไม่ต่ำกว่า 30 ในโหมดผู้เล่นหลายคน) และมีตัวจำกัด FPS ที่ใช้ได้แม้เปิด VSync"),
 ],
 measured="วัดบนโน้ตบุ๊ก RTX 3060 ที่ 3440×1440 และ 100 FPS: ที่ความละเอียดเรนเดอร์ 50% กำลังไฟของ GPU ลดจาก 44 W เหลือ 30 W ผลลัพธ์ขึ้นอยู่กับฮาร์ดแวร์ของคุณ",
 h_notes="ควรรู้",
 notes=[
  "การตั้งค่าอยู่ในตัวเลือกของเกม หน้า \"OptiFix\" การเปลี่ยนแปลงมีผลทันที",
  "ไม่แก้ไขไฟล์เกมใด ๆ ทุกอย่างทำงานขณะเกมเปิดอยู่และย้อนกลับเมื่อปิดม็อด",
  "ติดตั้งแค่คุณคนเดียวก็พอ เพื่อนเข้าร่วมได้โดยไม่ต้องติดตั้ง",
 ]),
"tr-TR": dict(
 title="OptiFix - Güç Tasarrufu ve Daha Az Isınma!",
 intro="Sephiria sade görünse de işlemcinizi ve ekran kartınızı gerekenden çok daha fazla çalıştırır: bilgisayar ısınır, fanlar gürültü yapar ve güç tüketimi artar. OptiFix, oyunun her karede yaptığı gereksiz işi ortadan kaldırır; böylece kare hızınız düşmeden daha az güç harcar, daha serin ve sessiz çalışır.",
 h_what="Ne yapar",
 what=[
  ("Render çözünürlüğü", "oyun dünyasını varsayılan olarak %50'de çizer ve keskin, piksel hassasiyetinde bir filtreyle tekrar büyütür. Piksel sanatı tüm ayrıntısını korur, arayüz tam çözünürlükte kalır. En düşük güç tüketimi için %25 seçeneği de var."),
  ("Ekran efektleri yalnızca görünürken", "oyun, ekranda hiçbir şey yokken bile her karede iki tam ekran efekti (glitch ve bozulma) işler. Artık yalnızca bir efekt gerçekten ekrandayken çalışırlar."),
  ("HDR render kapalı", "oyunun dahili renk hassasiyetini düşürür. Bu, monitöre HDR çıkışı değildir; ekran ayarlarınız etkilenmez."),
  ("Daha az iş parçacığı", "Unity neredeyse her CPU iş parçacığı için bir çalışan iş parçacığı başlatır, ama bu oyunun arka plan işleri çok küçüktür. 4 tane kullanmak boştaki çekirdeklerin uyumasını sağlar."),
  ("Tek oyunculu ağ kısayolu", "tek başınıza oynarken oyun ağ güncellemelerini paketleyip kendine gönderir ve yok sayar. Mod bu gönderimi atlar ve biri katıldığı anda bırakır."),
  ("Arka plan FPS ve FPS sınırı", "oyun penceresi arka plandayken 15 FPS'ye düşer (çok oyunculuda asla 30'un altına inmez). VSync açıkken bile çalışan isteğe bağlı bir FPS sınırı da vardır."),
 ],
 measured="RTX 3060'lı bir dizüstünde 3440×1440 ve 100 FPS'de ölçüldü: %50 render çözünürlüğünde GPU güç tüketimi 44 W'tan 30 W'a düştü. Sonuçlar donanımınıza göre değişir.",
 h_notes="Bilmekte fayda var",
 notes=[
  "Ayarlar oyunun seçeneklerinde, \"OptiFix\" sayfasındadır. Değişiklikler hemen uygulanır.",
  "Hiçbir oyun dosyası değiştirilmez. Her şey oyun çalışırken uygulanır ve modu kapattığınızda geri alınır.",
  "Yalnızca sizin yüklemeniz yeterli. Arkadaşlarınız yüklemeden katılabilir.",
 ]),
}

ORDER = ["en-US", "ko-KR", "ja-JP", "zh-CN", "zh-TW", "de-DE", "fr-FR", "es-ES", "it-IT", "pl-PL", "pt-BR", "ru-RU", "sv-SE", "th-TH", "tr-TR"]
COLON = {"zh-CN": "：", "zh-TW": "：", "ja-JP": "："}


def plain(t, lang):
    c = COLON.get(lang, ": ")
    lines = [t["intro"], "", t["h_what"]]
    lines += [f"• {name}{c}{text}" for name, text in t["what"]]
    lines += ["", t["measured"], "", t["h_notes"]]
    lines += [f"• {n}" for n in t["notes"]]
    return "\n".join(lines)


def bbcode(t, lang):
    c = COLON.get(lang, ": ")
    out = [t["intro"], "", f"[h2]{t['h_what']}[/h2]", "[list]"]
    out += [f"[*][b]{name}[/b]{c}{text}" for name, text in t["what"]]
    out += ["[/list]", "", f"[i]{t['measured']}[/i]", "", f"[h2]{t['h_notes']}[/h2]", "[list]"]
    out += [f"[*]{n}" for n in t["notes"]]
    out += ["[/list]"]
    return "\n".join(out) + "\n"


def main():
    assert sorted(TEXT) == sorted(ORDER)
    for lang in ORDER:
        t = TEXT[lang]
        assert len(t["what"]) == 6 and len(t["notes"]) == 3, lang
        assert len(t["title"]) <= 128, lang
        assert len(plain(t, lang)) <= 7999 and len(bbcode(t, lang)) <= 7999, lang
    meta_path = package / "metadata.json"
    meta = json.loads(meta_path.read_text(encoding="utf-8"))
    meta["info"]["title"] = {lang: TEXT[lang]["title"] for lang in ORDER}
    meta["info"]["description"] = {lang: plain(TEXT[lang], lang) for lang in ORDER}
    meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    for lang in ORDER:
        t = TEXT[lang]
        folder = root / "description" / lang
        folder.mkdir(parents=True, exist_ok=True)
        (folder / "title.txt").write_text(t["title"], encoding="utf-8")
        (folder / "description.txt").write_text(bbcode(t, lang), encoding="utf-8")
    print(f"wrote metadata.json and {len(ORDER)} BBCode descriptions")


if __name__ == "__main__":
    main()
