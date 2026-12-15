# Navi

*Formerly Gamepad Kumanda · eski adı Gamepad Kumanda*

Use your gamepad as a remote for Windows: move the mouse, scroll, click, change the volume
and control media from the couch or bed. A small tray app (WPF, .NET 10).

The app stays out of the way: games and other apps see your gamepad as usual. Press
**LB + RB + LS + RS** (on a DualSense: **L1 + R1 + L3 + R3**) together to turn on command mode;
only then does the gamepad drive the PC, and games stop seeing it until you turn the mode off.

UI language: Turkish.

![Gamepad tab](site/xbox.png)

## What it does

- **Command mode:** a short press of the combo locks it on or off; holding the combo keeps it on only
  while you hold. It works in games too (turn the volume down mid-game); a short on-screen notice shows
  when it turns on or off. It turns itself off after a chosen idle time or when the gamepad disconnects.
- **Games don't see command mode:** with the free [HidHide](https://github.com/nefarius/HidHide) and
  [ViGEmBus](https://github.com/nefarius/ViGEmBus) drivers installed, the real gamepad is hidden from other
  apps and they get a virtual Xbox controller instead. With command mode off everything passes through
  (vibration too); with it on, games and apps like Stremio receive nothing. The gamepad is visible again
  when you quit the app. An optional one-time admin task restarts the gamepad once so apps that were already
  open (Steam, Stremio) let go of it too; otherwise unplug and replug it once.
- **Mouse and scrolling:** one stick moves the pointer, the other scrolls; speed, acceleration curve,
  dead zone and scroll speed are adjustable.
- **Buttons:** click a button on the drawing and choose what it does: left / right / middle click,
  volume, play / pause, next / previous track, arrow keys, Enter, Esc, Space, Backspace, touch keyboard,
  Start menu, Task View, browser back / forward, show desktop, full screen (F11), close window (Alt+F4),
  HDR on / off, and switching the display between "PC screen only" and "extend". RB / R1 opens the touch
  keyboard by default (LB and RB act when released on their own, never while forming the combo).
  Show desktop and Task View also work over games that run as administrator.
- **Administrator programs:** Windows blocks simulated mouse and keys for programs that run as administrator.
  An optional switch (General tab) starts Navi as administrator through a scheduled task, after one UAC prompt.
  It needs `Navi.exe` and `navi-yonetici-gorev.ps1` in `%LOCALAPPDATA%\Programs\Navi`.
- **Xbox or DualSense layout:** the live drawing and the button names follow the layout you pick
  in Settings (Xbox is the default).
- **Tray app:** starts with Windows if you want, shows a short on-screen notice when the mode changes,
  settings and a log live in `%APPDATA%\GamepadKumanda`.

## Controllers

The app reads XInput, so Xbox controllers (and most third-party "Xbox mode" pads) work directly.
A DualSense or DualShock needs a tool that presents it as an XInput controller, such as
Steam Input or DS4Windows.

## Build

    dotnet build src/GamepadKumanda/GamepadKumanda.csproj
    dotnet test tests/GamepadKumanda.Tests/GamepadKumanda.Tests.csproj

## Publish (single file, self-contained)

    dotnet publish src/GamepadKumanda/GamepadKumanda.csproj -c Release -o publish

---

## Türkçe

Kumandanı Windows için uzaktan kumandaya çevirir: koltuktan ya da yataktan fareyi oynat, kaydır,
tıkla, sesi ve müziği yönet. Tepside duran küçük bir uygulama.

Uygulama normalde kumandaya karışmaz; oyunlar kumandayı her zamanki gibi görür. **LB + RB + LS + RS**
(DualSense'te **L1 + R1 + L3 + R3**) tuşlarına birlikte basınca komut modu açılır, kumanda ancak o zaman
bilgisayarı yönetir.

- **Komut modu:** birleşime kısa basış kilitli açar / kapatır; basılı tutunca yalnız tutarken açık kalır.
  Oyundayken de açılır (oyunun ortasında sesi kısabilirsin); açılınca ve kapanınca ekranda kısa bir not çıkar.
  Seçtiğin süre hareketsiz kalınca ya da kumanda kopunca kendiliğinden kapanır.
- **Komut modunda oyunlar kumandayı görmez:** ücretsiz HidHide ve ViGEmBus sürücüleri kuruluysa gerçek kumanda
  diğer programlardan gizlenir, onlar yerine sanal bir Xbox kumandası görür. Komut modu kapalıyken her şey aynen
  geçer (titreşim de); açıkken oyunlara ve Stremio gibi programlara hiçbir şey gitmez. Uygulamadan çıkınca kumanda
  yeniden görünür. Önceden açık programlar (Steam, Stremio) için kumandayı bir kez çıkarıp tak ya da Genel
  sayfasındaki tek seferlik yönetici görevini kur.
- **Fare ve kaydırma:** bir çubuk imleci, öbürü sayfayı kaydırır; hız, ivme, ölü bölge ayarlanır.
- **Tuşlar:** çizimdeki tuşa tıkla, ne yapacağını seç (tıklama, ses, medya, ok tuşları, ekran klavyesi,
  Başlat menüsü, görev görünümü, Alt+F4, HDR, ekran modu ve dahası). RB / R1 varsayılan olarak ekran klavyesini
  açar. Masaüstü ve görev görünümü yönetici olarak çalışan oyunların üstünde de çalışır.
- **Yönetici programları:** Windows, yönetici olarak açılan programlara taklit fare ve tuşları iletmez. Genel
  sayfasındaki anahtar Navi'yi yönetici olarak başlatır; bir kez UAC onayı ister. `Navi.exe` ve
  `navi-yonetici-gorev.ps1` dosyaları `%LOCALAPPDATA%\Programs\Navi` klasöründe olmalı.
- **Xbox ya da DualSense düzeni:** çizim ve tuş adları Genel sayfasındaki seçime göre değişir.
- **Kumandalar:** XInput okunur; Xbox kumandaları doğrudan çalışır. DualSense / DualShock için
  Steam Input ya da DS4Windows gibi bir araç gerekir.

İndir: [Sürümler](https://github.com/AcarPlus/gamepad-kumanda/releases/latest) ·
Tanıtım sayfası: [acarplus.github.io/gamepad-kumanda](https://acarplus.github.io/gamepad-kumanda/)

Xbox, Microsoft Corporation'ın; DualSense ve PlayStation, Sony Interactive Entertainment'ın ticari
markalarıdır. Bu proje onlarla bağlantılı değildir.

## License

[MIT](LICENSE)
