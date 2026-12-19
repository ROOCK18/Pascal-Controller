# Pascal-Controller – teljes eszközleírás

Firmware **v1.0.0** · Android-app „Controll" · minden funkció hardveren kipróbálva és működik (a fejlesztő ellenőrzése szerint).

Ez a dokumentum az eszköz **teljes képességét** írja le: mit tud, mit lehet rákötni, hogyan kell kezelni, hogyan működik minden automatika, és milyen protokollon beszél. A fejlesztői részleteket (build, hibák) a [README.md](README.md) és a [HIBAK.md](HIBAK.md) tartalmazza.

> **Elektromos adatok:** 12 V bemeneti táp, 12 V-os PWM-kimenetek (ventilátor max. 1 A, RGB max. 25 W / ~2 A), relénként 230 V / 10 A. Részletek a [16. szakaszban](#16-elektromos-adatok).

---

## Tartalom

1. [Áttekintés](#1-áttekintés)
2. [Hardver és lábkiosztás](#2-hardver-és-lábkiosztás)
3. [Mit lehet rákötni](#3-mit-lehet-rákötni)
4. [Üzemmódok](#4-üzemmódok)
5. [Szenzorok és mérés](#5-szenzorok-és-mérés)
6. [Ventilátorok](#6-ventilátorok)
7. [Relék](#7-relék)
8. [RGB LED-szalag](#8-rgb-led-szalag)
9. [Közeledés-automatika](#9-közeledés-automatika)
10. [Riasztások és figyelmeztetések](#10-riasztások-és-figyelmeztetések)
11. [Kijelző és kezelés az eszközön](#11-kijelző-és-kezelés-az-eszközön)
12. [Kapcsolatok: Bluetooth, WiFi, MQTT, OTA](#12-kapcsolatok)
13. [Android-app](#13-android-app)
14. [Biztonság](#14-biztonság)
15. [BLE parancsok referenciája](#15-ble-parancsok-referenciája)
16. [Elektromos adatok](#16-elektromos-adatok)
17. [Korlátok és ismert tulajdonságok](#17-korlátok-és-ismert-tulajdonságok)

---

## 1. Áttekintés

Az eszköz egy **ESP32-alapú (LilyGO TTGO T-Display, 1,14" 240×135 színes kijelzővel) vezérlő**, amely:

- **két hőmérőt** (PT1000 / NTC) vagy **egy DHT11 páratartalom-szenzort** vagy **fizikai kapcsolókat** olvas,
- **két PWM-es ventilátort** szabályoz (fordulatszám + PWM-frekvencia),
- **két relét** kapcsol,
- egy **RGB LED-szalagot** vezérel (kalibrálható színekkel),
- ezeket **automatikák** (termosztát, időzítők, kapcsoló-logika, görbék, közeledés) szabályozzák,
- **Bluetooth LE-n** az Android-appal, **MQTT-n** Home Assistanttal (és azon át Google Home / Alexa / Apple Home rendszerrel) irányítható,
- **OTA-val** (Bluetooth-on vagy WiFi-n) frissíthető,
- a beállításai **áramszünet után is megmaradnak** (NVS flash).

Tipikus felhasználás: terrárium, akvárium, növénynevelő sátor, szekrény- vagy szerverszekrény-hűtés, bármi, ahol hőmérséklet szerint kell fűteni/hűteni, szellőztetni és világítani.

### Főbb számok

| Tulajdonság | Érték |
|---|---|
| MCU | ESP32 (TTGO T-Display), 16 MB flash |
| Kijelző | 240×135, ST7789, LVGL 9.2 megjelenítés |
| Hőmérő bemenet | 2 db, 12 bites ADC, 16-os átlagolás, 2,2 kΩ felhúzó a 3,3 V-ra |
| Ventilátor-kimenet | 2 db, PWM 10 Hz – 25 kHz, 8 bit |
| Relé-kimenet | 2 db |
| RGB-kimenet | 3 csatorna, PWM 250 Hz, 8 bit (256 szint), 17 pontos kalibrációs táblázattal |
| Gombok | 2 db beépített (bal GPIO0, jobb GPIO35) |
| Időzítő slot | 8 (firmware) / 5 (app) csatornánként |
| Hőmérséklet-görbe | max. 5 pont ventilátoronként |
| Firmware-méret | ~1,76 MB, két 6 MB-os OTA-partíció |

---

## 2. Hardver és lábkiosztás

| Funkció | GPIO | Csatlakozó láb | Megjegyzés |
|---|---|---|---|
| NTC1 / hőmérő 1 (analóg) | 37 | 15 | csak bemenet (ADC1) |
| NTC2 / hőmérő 2 (analóg) | 38 | 16 | csak bemenet (ADC1) |
| Relé 1 | 33 | 19 | |
| Relé 2 | 32 | 18 | |
| Ventilátor 1 engedélyező | 27 | 22 | automatikusan követi a PWM-et (>0 → HIGH) |
| Ventilátor 2 engedélyező | 26 | 21 | |
| RGB engedélyező | 25 | 20 | a ki-be kapcsolás ezen megy |
| Ventilátor 1 PWM | 13 | – | |
| Ventilátor 2 PWM | 12 | – | |
| RGB piros PWM | 2 | – | |
| RGB zöld PWM | 17 | – | |
| RGB kék PWM | 15 | – | |
| DHT11 táp | 21 | 3 | 47 Ω-on át az NTC1 csatlakozó 1-es lábára |
| DHT11 adat | 22 | 4 | 47 Ω-on át az NTC2 csatlakozó 1-es lábára |
| Bal gomb | 0 | – | belső felhúzással; boot-strapping láb, flash-elés alatt ne tartsd nyomva |
| Jobb gomb | 35 | – | csak bemenet, külső felhúzás a NYÁK-on |
| Kijelző háttérvilágítás | 4 | – | PWM 5 kHz |
| Kijelző (SPI) | MOSI 19, SCLK 18, CS 5, DC 16, RST 23 | – | gyári T-Display |

**Hardveradottságok a NYÁK-on:** a hőmérők felhúzó ellenállása **R10/R11 = 2,2 kΩ** a **3,3 V**-ra (a firmware-ben fix: `SENSOR_PULLUP_OHM`, `SENSOR_VSUPPLY`). A relé-meghajtók bemenetére ~10 kΩ lehúzó ellenállás javasolt a relé-kattanás ellen (lásd HIBAK.md).

**Indulási viselkedés:** a firmware az első utasításaként minden kimenetet (relék, ventilátor- és RGB-engedélyezők) alacsony szintre húz, még a kijelző és a Bluetooth indulása előtt. Így bekapcsoláskor a lebegő lábak nem kattintják meg a relét.

---

## 3. Mit lehet rákötni

| Kategória | Darab | Típus / leírás |
|---|---|---|
| **Hőmérő** | 2 | **PT1000** (alapértelmezett), **NTC 10k**, vagy **egyedi** NTC (tetszőleges R₀ / T₀ / β). Szenzoronként állítható. |
| **Páratartalom + hőmérséklet** | 1 | **DHT11** modul (a vezérlő táplálja a GPIO21-ről, adat a GPIO22-n). |
| **Fizikai kapcsoló / végálláskapcsoló** | 1–2 | Szimpla záró-érintkező (pl. ajtókapcsoló, úszókapcsoló, nyomógomb). Az NTC-lábra köthető, zárva ~0 V, nyitva magas jel. |
| **Ventilátor** | 2 | PWM-vezérelhető (4 vezetékes PC-ventilátor jellegű, vagy MOSFET-es meghajtóval bármi). Saját PWM-frekvencia (10 Hz – 25 kHz) csatornánként. |
| **Relé** | 2 | Fűtő-, hűtő-, zsilip-, szivattyú-, mágnesszelep-, lámpa-vezérlés a relé kontaktusain át. |
| **RGB LED-szalag** | 1 | Közös anódos/katódos, az áramkör meghajtója szerint (3 PWM-csatorna + engedélyező). |

Hőmérő nélküli kapcsoló-üzem is van (lásd a [4. szakaszt](#4-üzemmódok)): ilyenkor a hőmérő-lábak kapcsolóbemenetként működnek.

A hőmérők és a DHT11 ugyanarra az NTC1/NTC2 csatlakozóra kerülnek, ezért **az üzemmód döntse el**, mi van ott bekötve.

---

## 4. Üzemmódok

Az üzemmód azt állítja be, mi van bekötve az NTC1/NTC2 csatlakozóra. Váltás: eszköz menüjében *Beállítások → Mód*, vagy az appban a *Beállítások → Üzemmód* választóval.

| # | Mód | NTC1 láb (GPIO37) | NTC2 láb (GPIO38) | Elérhető automatikák |
|---|---|---|---|---|
| 0 | **2 hőmérő** | hőmérő 1 | hőmérő 2 | termosztát, görbék, időzítők |
| 1 | **1 hőmérő** | hőmérő 1 | – | termosztát, görbék, időzítők |
| 2 | **Páratartalom** | táp (DHT11 VCC) | adat (DHT11 DATA) | hőmérséklet + páratartalom alapú termosztát |
| 3 | **Kapcsoló + hőmérő** | hőmérő 1 | **K1 kapcsoló** | termosztát + kapcsoló-logika (K1 nyitott/zárt) |
| 4 | **2 kapcsoló** | **K1 kapcsoló** | **K2 kapcsoló** | kapcsoló-logika (4 állapot-kombináció), időzítők; **nincs hőmérő**, ezért nincs termosztát |

Fontos szabályok:
- A 4. módban a hőmérő-alapú termosztát és görbék **szándékosan nem futnak**, nehogy a kapcsoló-jelből számolt értelmetlen „hőfok" alapján avatkozzon be valami.
- A 0–2. módban a kapcsoló-logika nem fut (ott a lábak hőmérők).
- A 2. módban a DHT11 tápját csak ebben a módban adja a GPIO21; más módban mindkét DHT-láb nagyimpedanciás bemenet, hogy ne zavarja az NTC mérését.

---

## 5. Szenzorok és mérés

### Hőmérők (PT1000 / NTC)

- **Mérés:** a láb egy fix 2,2 kΩ-os ellenálláson át a 3,3 V-ra van húzva, a szenzor a földre kerül. A firmware a kalibrált ADC-feszültségből (mV, `analogReadMilliVolts`, **16 mérés átlaga**) számolja az ellenállást:
  `R = 2200 · V / (3,3 − V)`.
- **Típusok:**

| Típus | Modell | Alapérték |
|---|---|---|
| **PT1000** | Callendar–Van Dusen (T ≥ 0: zárt alak, T < 0: Newton-iteráció a C taggal) | R₀ = 1000 Ω, T₀ = 0 °C |
| **NTC 10k** | β-modell | R₀ = 10 000 Ω, T₀ = 25 °C, β = 3977 |
| **Egyedi** | β-modell | szabadon állítható R₀, T₀, β |

- **Kompenzáció:** szenzoronként egy tetszőleges (negatív is lehet) ofszet °C-ban, ami hozzáadódik a mérthez (*Beállítások → Kompenzáció*).
- **Hibafelismerés:** a mérés `NaN`-t („--") ad, ha
  - a feszültség < 15 mV (**rövidzár**),
  - a feszültség > 3100 mV vagy a tápfeszültség közelében van (**szakadás / telítés**),
  - a számolt hőmérséklet −100 °C alatt vagy 400 °C felett van (**értelmezhetetlen**).
  Szenzorhibánál a hozzárendelt relé-termosztát **biztonságosan KI-re áll**.
- **Felbontás:** a 2,2 kΩ felhúzóval a PT1000 kb. **3,4 ADC-lépés/°C** felbontást ad. A **PT100** és a **100 kΩ-os NTC** ezzel a hardverrel **nem mérhető** (a jel telítésbe, illetve túl kicsire esik).

### DHT11 (páratartalom)

- Saját, könyvtár nélküli bit-bang kiolvasás, ellenőrző-összeggel.
- Egész % és egész °C felbontás (a DHT11 sajátossága).
- Bekapcsolás után ~1,5 mp felfutási idő, a méréseket legalább 1 mp-enként végzi.
- Ha 15 mp-ig nincs érvényes mérés, az érték `NaN` lesz (nem marad elavult adat).

### Fizikai kapcsolók

- Kapcsoló „zárt", ha az analóg érték < 2000 (a 12 bites skálán, ~félskála). Nyitva magas jelet ad a felhúzó.
- A kapcsoló az NTC-lábra köthető; a mód dönti el, melyik láb K1 és melyik K2 (lásd a [4. szakaszt](#4-üzemmódok)).

A szenzorok frissítési ritmusa **500 ms**; ennyi időnként fut le a termosztát, a kapcsoló-logika, az időzítők és a közeledés-felülírás.

---

## 6. Ventilátorok

Két független ventilátor-csatorna (V1, V2). Mindegyik:

- **Fordulatszám:** 0–100 % (8 bites PWM, 0–255).
- **PWM-frekvencia:** 10 Hz – 25 000 Hz csatornánként, az appban gyorsválasztóval (**30 Hz**, **20 kHz**, **egyedi**). Alapérték: 30 Hz.
- **Engedélyező láb:** automatikusan követi a PWM-et (> 0 → BE, 0 → KI), függetlenül attól, honnan jött a parancs.
- **Üzem:** **Automata** (az automatikák döntenek) vagy **Kézi** (az appból / menüből / MQTT-ből adott érték marad). A kettő kizárja egymást.

### Automatikák ventilátorra

1. **Hőmérséklet-görbe (termosztát)** – 1–5 pont, ponton belül *hőmérséklet → fordulatszám % → PWM-frekvencia*.
   - A pontok közt a **fordulatszám lineárisan interpolál**.
   - A **frekvenciát nem interpolálja** (a gyakori `ledcAttach` instabil fordulatot adna), hanem a mérthez **legközelebbi pont** frekvenciáját veszi át.
   - Forrás: az 1. vagy 2. hőmérő.
   - 1 pontnál a görbe konstans %-ot ad.
2. **Napi időzítő** – napok szerint (hétfő–vasárnap maszk), időpont + fordulatszám % slotok (a firmware 8 slotig, az app 5-ig). A legutóbbi, ma már elmúlt esemény érvényes a következőig.
3. **Kapcsoló-logika** (3. és 4. mód) – a K1/K2 állapot szerint állapotonként külön **% és PWM-frekvencia**, vagy **„görbe szerint"** (ilyenkor a hőmérséklet-görbe dönt).
4. **Közeledés** – lásd [9. szakasz](#9-közeledés-automatika).

A kapcsoló-logika az automatikák után fut, ezért felülbírálja a termosztátot (kivéve a „görbe szerint" esetet).

---

## 7. Relék

Két relé (R1, R2). Mindegyik: **Automata / Kézi** üzem, kézi BE/KI, és az alábbi automatikák.

### Termosztát (hiszterézis)

- Két küszöb: **Bekapcsol** és **Kikapcsol** (°C, vagy % páratartalom-módban).
- **Fűtés:** `Bekapcsol < Kikapcsol` → BE hidegben, KI melegben.
- **Hűtés:** `Bekapcsol ≥ Kikapcsol` → BE melegben, KI hidegben.
- A hiszterézis megakadályozza, hogy a relé a küszöb körül csapkodjon.
- Forrás: az 1. vagy 2. hőmérő, (páratartalom-módban) a páratartalom.
- **Szenzorhibánál a relé biztonságosan KI-re áll.**
- **Napszakfüggő termosztát (bekapcsolható, alapból KI):** nappal a fenti Bekapcsol/Kikapcsol érték, az éjszaka kezdete és a nappal kezdete között egy külön éjszakai értékpár. Az „Átmenet (perc)” a két érték között lineárisan vált a határ után (0 = ugrás). Hőmérsékletre és páratartalomra is, mindkét relén. Beállítás: app (Termosztát → „Napszakfüggő termosztát”) vagy az eszköz menüje (Termosztát → Napszak).

### Időzítő

Napok szerint, időpont + BE/KI slotok. A legutóbbi elmúlt esemény érvényes a következőig.

### Kapcsoló-logika (3–4. mód)

K1/K2 állapot-kombinációnként: **mindig BE**, **mindig KI**, vagy **„termosztátot követi"** (csak a 3. módban értelmezhető; a 4. módban biztonsági okból KI).

### Kapuzás (impulzus, „RelayTimer")

Idő alapú relékapcsolás, amely **minden automatikánál elsőbbséget** élvez (csak a Kézi üzemmód kerüli meg):

- **Mód:** *Fix idő* (a váltás után mindig pontosan ennyi ideig tart) vagy *Max idő* (követi a jelet, csak felülről korlátozza).
- **Időtartam:** mp-ben.
- **Állapot-szűrő:** csak a **BE**, csak a **KI**, vagy **MIND** irányú váltásra érvényes; a nem felügyelt irányú váltás azonnal megtörténik.
- **Zárolás** a szakasz vége után: *Nincs* · *Idő alapú* (X mp-ig nem reagál) · *Jelváltásig* (addig nem reagál, amíg a forrás akár egy pillanatra vissza nem kéri a szakasz előtti állapotot).
- A szakasz végén a relé arra az állapotra áll vissza, amelyben a váltás **előtt** volt (nem feltétlenül KI).

Használat: zsilip, szivattyú, fűtés minimális be- és kiidővel, ami védi a kompresszort vagy a kontaktust.

### Relé-impulzus parancs

`PULSE:<R1|R2>:<mp>` – a relé a megadott másodpercre bekapcsol, majd kikapcsol (0 mp = a Kapuzás beállított ideje). OTA alatt is működik, hogy a relé ne ragadjon be.

### Közeledés

Lásd [9. szakasz](#9-közeledés-automatika).

---

## 8. RGB LED-szalag

- **3 csatorna (R, G, B)**, PWM 250 Hz, 8 bit; külön engedélyező láb (GPIO25) a ki-be kapcsoláshoz.
- **Kézi vezérlés:** színkerék / `#RRGGBB` kód, fényerő, BE/KI (app, eszköz menüje, MQTT).
- **Automata / Kézi:** egymást kizáró üzemmód. **Automata** állapotban a kézi RGB-vezérlés nem működik (a színkerék, fényerő, BE/KI szürke), **Kézi** állapotban egyik automatika sem ír az RGB-re.

### RGB automatikák

Elsőbbség: **közeledés → időzítő → hőmérséklet-görbe → napszak-görbe**. Az átmeneteket az eszköz lineárisan, átmenet-motoron át adja ki.

| Automatika | Beállítás |
|---|---|
| **Időzítő** | napok (H–V) + max. 5 slot: *időpont, BE/KI, szín, fényerő %, átmeneti idő* (BE: felfutás, KI: lefutás). A legutóbbi elmúlt mai esemény érvényes a következőig. |
| **Hőmérséklet-görbe** | forrás (1. vagy 2. hőmérő) + max. 5 pont: *hőmérséklet, szín, fényerő %*; a pontok közt folyamatos átmenet. |
| **Napszak-görbe** | napok + max. 10 pont: *időpont, max. fényerő %* (szín nincs); a pontok közt folyamatos átmenet, **éjfélen át körbeér**. Ha fut, **minden automatika (közeledés, időzítő, hőmérséklet-görbe) fényerejét ez adja**; 0 % = sötét szakasz. Az appban grafikon mutatja a görbét. |
| **Közeledés** | X méteren belülre érve a beállított *színnel* és *fényerővel* felfut. Módok: *csak felkapcsol* · *amíg ott vagyok világít* (távozásra kikapcsol; ha a kapcsolat 15 mp-ig megszakad, az eszköz távozottnak veszi) · *X mp-ig világít*. Külön *felfutási* és *lefutási idő*. Opcionálisan a fényerő a napszak-görbe pillanatnyi értékére korlátozott. |

### Színkalibrálás

A LED-szalagok csatornái eltérően erősek (tipikusan a piros gyengébb), ezért a „fehér" nem lesz semleges. A kalibráció ezt egyenlíti ki; **minden színre érvényes** (kézi, időzítő, görbék, közeledés, MQTT), mert a PWM-kiadás a kalibrációs táblázaton át megy (`setPWM()`).

- **Kézi kalibráció:** az RGB oldal *Kalibrálás* gombja. Három csúszka (piros, zöld, kék, számmezővel is) állítja a csatornák fényerejét (%), a LED-ek közben fehéren világítanak. **MENTÉS** → az **eszközbe** tárolja (NVS), így másik telefonnal is érvényes.
- **Kalibrálás kamerával (automatikus):** a telefon kamerája (CameraX, rögzített expozíció és napfény-fehéregyensúly) méri a LED fényét, miközben az app BLE-n végigfuttatja a csatornákat. Csatornánként egy **17 pontos táblázatot** számol (logikai szint → PWM-kitöltés), így a kimenő fény **arányos a szinttel** (nincs korai nyitás vagy kimaradó szint), és a csatornák maximuma kiegyenlített, a `#FFFFFF` a kamera szerint semleges fehér. Ajánlott: sötétben, nyugodt kézzel, a LED-re irányítva.
- **Kalibráció használata** kapcsoló és **Törlés** (alaphelyzet: minden csatorna 100 %).
- Kalibrálás / referencia-fehér közben az automatikák és a kézi RGB-vezérlés szünetel, az eszköz kijelzőjén a mód-sorban „Kalibrálás" látszik. A mód parancs nélkül **2 perc után**, vagy a BLE-kapcsolat megszakadásakor magától véget ér.
- **Korlát:** a 8 bites PWM miatt a legalacsonyabb fényerőknél a szintek durvábbak lehetnek (különösen a korán nyitó, kék csatornán).

---

## 9. Közeledés-automatika

A telefon (app) a **BLE jelerősségből (RSSI)** becsüli az eszköz távolságát, és `PROX_TRIGGER` parancsot küld, amikor X méteren belülre ér. Az app egy Android **előtér-szolgáltatással** figyeli az utoljára használt eszközt (az Android kötelezően mutat hozzá egy minimális, néma értesítést).

Csatornánként állítható (Vezérlés → Automatikák beállítása):

| Csatorna | Mit csinál közeledéskor |
|---|---|
| **Ventilátor 1–2** | a megadott fordulatszám %-ra áll az időtartamra, utána visszaáll az előző értékre (0 mp = marad) |
| **Relé 1–2** | az időtartamra BE vagy KI (0 mp = a relé Kapuzás-ideje); alatta az automatika nem írja felül, utána átveszi |
| **RGB** | külön oldalon: szín, fényerő, felfutás, világítási mód (lásd 8. szakasz) |

- **Szabály:** csak a **Automata** állapotú csatorna reagál (ugyanúgy, mint a többi automatika).
- **Újraélesedés:** *teljes kapcsolatszakadás után* / *ha X méteren kívül vagyok* / *X mp múlva, ha X méteren kívül vagyok*.
- **Távolság** és újraélesedés az appban tárolódik, a „mit/meddig" és a bekapcsolás az eszközön is.
- **Beállítások → Automatikus csatlakozás közeledéskor:** csak annyi, hogy az app az eszköz közelében magától csatlakozik.
- **Pontosság:** a távolság becsült, falak, test, környezet miatt több méteres eltérés lehet.

---

## 10. Riasztások és figyelmeztetések

### Globális riasztás (a két hőmérőre közös)

Beállítások → Értesítések. Be-ki kapcsolható állapotok:
- **szenzorhiba** (szakadt szál, rövidzár, értelmezhetetlen érték),
- **túl alacsony hőmérséklet** (alsó határ),
- **túl magas hőmérséklet** (felső határ).

Az eszköz `ALERT:<szenzor>:<állapot>:<érték>` sort küld (állapot: 0 rendben, 1 szenzorhiba, 2 túl alacsony, 3 túl magas); az app ebből **Android értesítést** készít. Az új állapotnak legalább **5 mp-ig** fenn kell állnia, a határoknál **0,5 °C hiszterézis** van, ezért nincs „villogó" riasztás. Az eszköz kijelzőjén **piros felkiáltójel** jelzi.

Ha az app épp nincs csatlakozva, az állapot megmarad, csatlakozáskor a `GET_ALERT` újraküldi az aktív riasztásokat.

### Csatornánkénti figyelmeztetés

Vezérlés → Automatikák beállítása → Ventilátor 1–2 / Relé 1–2 alján. Szenzorhiba, túl alacsony, túl magas hőmérséklet, a csatorna szenzorához (a termosztátjáé) kötve; az app a csatorna nevével ír értesítést (`CALERT`). Az RGB-nek nincs szenzora, ott nincs.

> Az értesítés akkor érkezik meg, ha a telefon kapcsolatban van az eszközzel (BLE hatótáv, háttérfigyelés bekapcsolva). **Távoli értesítéshez** használd az MQTT / Home Assistant kapcsolatot.

---

## 11. Kijelző és kezelés az eszközön

### Főképernyő (idle)

```
┌──────────────────────────────────────────┐
│ dátum/idő (bal)  közép        [!] BT WiFi │  fejléc
│        2 hőmérő  (mód neve, kis betű)     │
│ ┌────────────┐ ┌────────────┐            │
│ │Hőmérséklet1│ │Hőmérséklet2│            │  szenzor-kártyák
│ │  24.3 °C   │ │  26.1 °C   │            │
│ └────────────┘ └────────────┘            │
│ [V1][V2][R1][R2][ RGB ]                   │  alsó sor
└──────────────────────────────────────────┘
```

- **Fejléc:** dátum / óra / nap neve (a beállított helyen: bal, közép vagy rejtett), a jobb szélén **WiFi** és mellette balra a **Bluetooth** jel (kis kép). A riasztás-jel (piros „!") a BT jeltől balra jelenik meg.
  - **WiFi:** zöld = csatlakozva, szürke = nincs kapcsolat.
  - **Bluetooth:** kék = csatlakozva, szürke = hirdeti magát (látható az appnak), piros = nem hirdet (hiba).
- **Mód-sor:** a fejléc alatt, középen, a legkisebb betűvel az aktív üzemmód teljes neve (kalibrálás közben „Kalibrálás").
- **Szenzor-kártyák:** a módtól függően 1–2 kártya (hőmérséklet / páratartalom / kapcsoló ZÁRT–NYITOTT). Színek: hőmérséklettől függő (hideg kék, normál zöld, meleg sárga, forró piros).
- **Alsó sor:** V1, V2 (5 lapátos, **forgó propeller** és %), R1, R2 (ON/OFF), RGB (aktuális szín pötty és ON/OFF).
- A kinézet az app színeit követi (sötét kártyák, piros akcentus); ékezetes magyar betűtípussal.

### Kezelés két gombbal

| Művelet | Hatás |
|---|---|
| Bal gomb (rövid) | **le** a menüben |
| Jobb gomb (rövid) | **fel** a menüben |
| Mindkét gomb egyszerre | **kiválasztás** (idle képernyőn: belépés a menübe) |
| Bal gomb hosszan | **vissza** |
| Jobb gomb hosszan | digit-szerkesztés (hosszú fel) |
| Érték-szerkesztőn bármelyik gomb 2 mp-ig nyomva | **automatikus ismétlés** (120 ms-onként), nem kell sokszor nyomogatni |
| WiFi-jelszó beírásakor mindkét gomb hosszan | **csatlakozás indítása** |

A menü 30 mp inaktivitás után automatikusan visszalép a főképernyőre. Alvó kijelzőnél az első gombnyomás **csak ébreszt**, nem hajt végre semmit.

### Menüszerkezet

- **Főmenü:** Beállítások · RGB szín · Ventilátor 1 · Ventilátor 2 · Relé 1 · Relé 2.
- **Beállítások:** Mód · Dátum/Idő · Szenzor beállítások · Kijelző · WiFi · MQTT · BLE védelem · Factory reset.
- **Ventilátor:** Auto/Kézi · Állapot · Kézi % · Frekvencia · Görbe pontjai (forrás, állapot, pontszám, pontonként hőmérséklet/PWM/frekvencia) · Logika.
- **Relé:** Auto/Kézi · Kézi BE/KI · Termosztát · Logika · Kapuzás (mód, időtartam, zárolás, zárolás ideje, állapot-szűrő).
- **Kijelző:** fényerő (0–100 %), elalvási idő (10 mp, 30 mp, 1, 3, 5, 10, 30 perc, 1 óra, soha).
- **Dátum/Idő:** év, hó, nap, óra, perc, mp; idő- és dátumformátum; óra / dátum / nap neve megjelenítési helye.
- **WiFi:** hálózatkeresés, jelszó beírása gombokkal, csatlakozás állapotjelzéssel.
- **MQTT:** állapot, bróker, név megtekintése.
- **BLE védelem:** PIN megtekintése, védelem ki-be, új PIN generálása.
- **Factory reset:** megerősítéssel, majd újraindul.

### Kijelző-kezelés

- **Háttérvilágítás** 5 kHz-es PWM-mel, fényerő állítható; **alvás**: a beállított idő után kikapcsol.
- **Dátumformátumok:** ÉÉÉÉ/HH/NN, NN/HH/ÉÉÉÉ, HH/NN/ÉÉÉÉ, HH/NN, NN/HH. **Időformátumok:** 24 órás mp-cel, 24 órás mp nélkül, 12 órás AM/PM.

---

## 12. Kapcsolatok

### Bluetooth Low Energy (NimBLE)

- **Szolgáltatás:** Nordic UART (`6E400001-B5A3-F393-E0A9-E50E24DCCA9E`), RX `…0002…`, TX `…0003…`. Eszköznév: `Pascal-Controller`.
- Soronkénti szöveges parancsprotokoll (lásd [15. szakasz](#15-ble-parancsok-referenciája)). A parancsok a fő szálon sorban futnak, a válaszok értesítésként érkeznek.
- Kapcsolat után **PIN-es hitelesítés** (lásd [14. szakasz](#14-biztonság)).
- Lecsatlakozás után az eszköz **automatikusan újra hirdeti magát**.

### WiFi

- Beállítás: eszköz menüjéből vagy az appból (hálózatkeresés, jelszó, csatlakozás, bontás és elfelejtés).
- Induláskor a **mentett hálózatra automatikusan** csatlakozik; 15 mp után időtúllépésről értesít.
- Használata: **OTA-letöltés**, **MQTT**.

### MQTT + Home Assistant

1. Állítsd be az eszköz WiFi-jét.
2. Appban: *Beállítások → Okosotthon*: bróker címe (pl. a Home Assistant gép IP-je, port 1883), felhasználó/jelszó, az eszköz neve, bekapcsolás, mentés.
3. A Home Assistantban az eszköz **magától megjelenik** (MQTT discovery; MQTT-integráció és egy bróker, pl. Mosquitto kell hozzá).

**Entitások:** hőmérő(k), páratartalom, kapcsoló-állapot (K1/K2, a módtól függően), Relé 1–2 (kapcsoló), Ventilátor 1–2 (fan, százalékkal), RGB (fény), és csatornánként egy **„automata" kapcsoló**.

**Témák:** `pascal/<id>/…` (az `id` a MAC utolsó 3 bájtjából jön, így több eszköz nem ütközik):

```
állapot:  pascal/<id>/temp1 | temp2 | hum | k1 | k2 | relay1 | relay2 |
          fan1/state | fan1/pct | fan2/state | fan2/pct | rgb/state | rgb/rgb |
          fan1_auto | fan2_auto | relay1_auto | relay2_auto | status
parancs:  ugyanezek "/set" végződéssel (ventilátor: /pct/set, RGB: /rgb/set)
```

- Egy csatornára érkező **kézi parancs a csatornát kézi módba kapcsolja** (különben a termosztát azonnal visszaírná). Az „automata" kapcsolóval állítható vissza.
- A hálózati rész **külön FreeRTOS-taskban** fut, így a csatlakozás nem állítja meg a kijelzőt vagy a vezérlést.
- A **Google Home, Alexa és Apple Home** a Home Assistanton keresztül éri el az eszközt (Home Assistant Cloud vagy Matter-híd).
- **Biztonság:** a jelszó titkosítatlanul tárolódik az eszköz flash-ében, a kapcsolat sima MQTT (TLS nélkül), csak megbízható helyi hálózaton használd. A jelszó BLE-n sosem megy vissza az appnak.

### Firmware-frissítés (OTA)

- **App → GitHub release:** az app lekéri az elérhető verziókat (a repó publikus, token nélkül), kiválasztható a telepítendő verzió, és az eszköz a WiFi-n tölti le (`OTA_URL`).
- **App → helyi `.bin`:** Bluetooth-on, 128 bájtos darabokban.
- **Partíciók:** két 6 MB-os OTA-slot + ~3,9 MB SPIFFS. Az új partíciós tábla csak USB-s teljes flash-eléssel (`firmware.factory.bin`) kerül fel.
- OTA alatt a firmware minden mást felfüggeszt (kijelző, szenzor, időzítő), hogy a flash-írás lépést tartson.

---

## 13. Android-app

**.NET 10 MAUI**, Android 8.0 (API 26) vagy újabb, Plugin.BLE. Fő fülek: **Adatok · Vezérlés · Napló**.

### Csatlakozás
- Eszközkereső; a csatlakoztatott eszközt az app megjegyzi, szétkapcsolódás után és induláskor **magától újracsatlakozik**, amint az eszköz hatótávban van.
- **Több mentett eszköz:** indításkor megkérdezi, melyikre csatlakozzon. Az eszközök **hely-nevet** kapnak (pl. „Terrárium"), szerkeszthető és elfelejthető.
- „Átcsatlakozás" gomb: kapcsolat bontása és azonnali keresés másik eszközre.
- A kézi „Lecsatlakozás" kikapcsolja az automatikus csatlakozást, amíg újra kézzel nem csatlakozol.
- Induláskor **figyelmeztet, ha a Bluetooth ki van kapcsolva**.

### Adatok
Szenzor 1–2 hőmérséklet-kártyák, Ventilátor 1–2 (fordulatszám és Hz), RGB mód és fényerő, Relé 1–2 állapot. Aktív relé/ventilátor = piros kártya, inaktív = szürke.

### Vezérlés
Ventilátor 1–2 (Automata/Kézi, fordulatszám, PWM-frekvencia 30 Hz / 20 kHz / egyedi), Relé 1–2 (Automata/Kézi, BE/KI), **Automatikák beállítása**.

### Automatikák (Időzítés)
Csatornánként: ⏱ **Időzítő** (napok, slotok), 🌡 **Termosztát** (ventilátor-görbe 1–5 pont, relé-hiszterézis) és **kapcsoló-logika** (K1/K2 kombinációk), **Kapuzás** (relé), **Közeledés**, **Figyelmeztetés**. Az aktuális hőmérséklet és a számított kimenet élőben látszik.

### RGB
Színkerék, `#RRGGBB` mező, fényerő, BE/KI, **Automata/Kézi** kapcsoló, **RGB automatikák** (időzítő, hőmérséklet-görbe, napszak-görbe grafikonnal, közeledés), **Kalibrálás** (csúszkák, kamera).

### Napló
Szöveges bejegyzések (jegyzetek az eszközről, szerkesztő oldallal).

### Beállítások
Csatlakozás után **minden menüpont azonnal látszik**, a lekérdezés csak a szövegeket tölti ki. Szakaszok:
- **Üzemmód** választó, **séma MENTÉS / BETÖLTÉS** (`.pcscheme` fájlba: a teljes beállításkészlet exportja/importja),
- **Hőmérő beállítások** (típus, névleges ellenállás, alap hőfok, β, szenzoronként) + **kompenzáció**,
- **Okosotthon (MQTT / Home Assistant)**,
- **Értesítések (riasztások)** + háttérfigyelés,
- **Kijelző** (fényerő, elalvási idő),
- **Dátum/Idő** (formátumok, megjelenítési hely),
- **Eszköz WiFi** (állapot, hálózatkeresés, csatlakozás, bontás/elfelejtés),
- **Firmware** (verzió, elérhető verziók, telepítés, helyi `.bin`),
- **Gyári visszaállítás**,
- **Automatikus csatlakozás közeledéskor**,
- **Eszközök keresése**, mentett eszközök listája.

### Megjelenés
Egységes sötét téma: kártyák sötétszürkék, a vezérlők világosabb szürke háttérrel (#5A5A5E) jól elütnek, a szövegek fehérek vagy világosszürkék (#AEAEB2), a fő műveletek piros gombok. Minden oldal ugyanazt a kártya- és gombstílust használja. Az oldalak a háttérben előre felépülnek a gyors megnyitásért.

---

## 14. Biztonság

- **BLE PIN-védelem:** az eszköz első induláskor (és gyári reset után) egy véletlen **6 jegyű PIN-t** generál (hardveres véletlenszám-generátor). A PIN a kijelzőn látható (*Beállítások → BLE védelem*), ott új PIN is generálható és a védelem ki-be kapcsolható.
- **A PIN sosem megy át a levegőn.** Challenge-response: `AUTH_BEGIN` → az eszköz egyszer használatos véletlen nonce-t küld (`AUTH_NONCE:`) → az app `HMAC-SHA256(PIN, nonce)`-szal válaszol (`AUTH:`) → `AUTH_OK`. Az összehasonlítás időállandós.
- **Hitelesítés nélkül** csak az `AUTH_BEGIN`, `AUTH:` és `GET_VER` megy; minden más (OTA, gyári reset, WiFi, minden vezérlés) `ERROR:AUTH_REQUIRED`-et kap. Minden új kapcsolat új hitelesítést kér.
- **Brute-force védelem:** 5 hibás próba után 1 percre zárol.
- **Az app a PIN-t eszközönként elmenti** (Android SecureStorage + tartalék Preferences + eszköznév szerint), és utána magától igazol. Átmeneti BLE-hiba nem törli, csak az eszköz kifejezett elutasítása.
- Régi firmware-rel (ami nem ismeri az AUTH-ot) az app változatlanul működik.
- **MQTT:** TLS nélkül, a jelszó a flash-ben titkosítatlan; csak megbízható helyi hálózaton használd.

---

## 15. BLE parancsok referenciája

A parancsok szöveges sorok (`\n`-nel zárva). A mezők `:`-tal vannak elválasztva. Az eszköz a legtöbb parancsra `…_OK` vagy `LOAD_…` sorral válaszol.

| Terület | Parancsok |
|---|---|
| **Hitelesítés** | `AUTH_BEGIN`, `AUTH:<hmac>`, `GET_VER` |
| **Kimenetek (kézi)** | `#RRGGBB`, `RGB_1`, `RGB_0`, `F1_1`, `F1_0`, `F2_1`, `F2_0`, `R1_1`, `R1_0`, `R2_1`, `R2_0`, `F<V1 hex 2 jegy><V2 hex 2 jegy>` (mindkét ventilátor PWM-je 00–FF, pl. `F80FF`), `PULSE:<R1\|R2>:<mp>` |
| **Mód és idő** | `SET_MODE:<0..4>`, `TIME:<ó>:<p>:<mp>`, `SET_DATE:<év>:<hó>:<nap>` |
| **Állapot lekérés** | `GET_STATE`, `GET_VER`, `GET_TMP`, `GET_ALL`, `GET_RGB`, `GET_CTR`, `GET_SENSRAW` |
| **Automata/Kézi** | `SET_AUTO:<F1\|F2\|R1\|R2\|RGB>:<0/1>` |
| **Termosztát** | `SET_THERM:<F1\|F2>:<be>:<szenzor>:<n>:<t1>:<p1>:<f1>:…` · `SET_THERM:<R1\|R2>:<be>:<ton>:<toff>:<szenzor>` · `GET_THERM:<csatorna>` · `DEL_THERM:<csatorna>` · napszakfüggő relé-termosztát: `SET_THSCHED:<R1\|R2>:<be>:<éj perc>:<nappal perc>:<éj BE>:<éj KI>:<átmenet perc>` · `GET_THSCHED:<R1\|R2>` |
| **Időzítők** | `SET_FTIMER:<F1\|F2>:<napok>:<ó>:<p>:<%>\|…` · `SET_RTIMER:<R1\|R2>:<napok>:<ó>:<p>:<0/1>\|…` · `GET_FTIMER`, `GET_RTIMER`, `DEL_FTIMER`, `DEL_RTIMER` |
| **Kapcsoló-logika** | `SET_LOGIC:<csatorna>:<be>:<v_OO>:<v_OC>:<v_CO>:<v_CC>:<axis2>[:<f_OO>…]` · `GET_LOGIC`, `DEL_LOGIC` |
| **Relé-kapuzás** | `SET_RHOLD:<R1\|R2>:<be>:<mp>:<zárolás mp>:<mód>:<zárolási mód>:<szűrő>` · `GET_RHOLD` |
| **Szenzor** | `SET_SENS:<1\|2>:<típus>:<R0>:<T0>:<β>` · `GET_SENS` · `SET_COMP:<ntc1>:<ntc2>` · `GET_COMP` |
| **Közeledés** | `SET_PROX:<csatorna>:<be>:<érték>:<mp>[:<művelet>]` · `GET_PROX` · `PROX_TRIGGER[:<csatorna>]` · `PROX_LEAVE:RGB` |
| **RGB automatikák** | `SET_RGBTIMER`, `SET_RGBTHERM`, `SET_RGBDAY`, `SET_RGBPROX`, `GET_RGBAUTO` |
| **RGB kalibrálás** | `CAL_BEGIN`, `CAL_RAW:r:g:b`, `CAL_END`, `REFWHITE:1/0`, `REFW:r:g:b`, `SET_RGBCAL:17:<R csv>:<G csv>:<B csv>`, `GET_RGBCAL`, `RGBCAL_ON:0/1`, `RGBCAL_RESET` |
| **Riasztások** | `SET_ALERT:<be>:<alsó be>:<alsó °C>:<felső be>:<felső °C>:<szenzorhiba>`, `GET_ALERT`, `SET_CALERT:<F1\|F2\|R1\|R2>:<be>:<szenzorhiba>:<alsó be>:<alsó °C>:<felső be>:<felső °C>`, `GET_CALERT` |
| **MQTT** | `SET_MQTT:<be 0/1>\|<host>\|<port>\|<user>\|<jelszó>\|<név>` (üres jelszó = a mentett nem változik), `GET_MQTT` |
| **Kijelző / dátum** | `SET_DISPLAY:<fényerő>:<alvás-index>`, `GET_DISPLAY`, `SET_DATEPOS:<óra>:<dátum>:<nap>:<időformátum>[:<dátumformátum>]`, `GET_DATEPOS` |
| **WiFi** | `SET_WIFI:<ssid>:<jelszó>` (azonnal csatlakozni is próbál), `GET_WIFI_STATUS`, `WIFI_SCAN`, `WIFI_DISCONNECT`, `WIFI_FORGET` |
| **Frissítés / reset** | `OTA_URL:<url>`, `UPDATE:<teljes méret>:<darabméret>` (BLE-OTA, 128 bájtos darabokkal), `FACTORY_RESET` |

Eszközről érkező, nem kért üzenetek: `ALERT:…`, `CALERT:…`, `WIFI_FAILED:…`, `PROX_OK:<n>`.

---

## 16. Elektromos adatok

| Adat | Érték |
|---|---|
| **Bemeneti tápfeszültség** | **12 V** (egyetlen fő táp) |
| Belső logikai feszültség | 3,3 V (ESP32, hőmérők 2,2 kΩ-os felhúzója) |
| **Ventilátor-kimenet** | **12 V** PWM-jel, **max. 1 A** csatornánként (2 csatorna) |
| **RGB LED-kimenet** | **12 V** PWM-jel, **max. 25 W (~2 A)** |
| **Relé-kontaktus** | **230 V / 10 A** relénként (2 relé) |
| Hőmérő-csatlakozó (NTC1/NTC2) | 1 = jel (és DHT11 táp/adat), 2 = GND |

**Teljesítmény-keret (számítás, nem mért érték):** a két ventilátor együtt max. 2 × 1 A = 2 A, az RGB-kimenet max. ~2 A, ez a 12 V-os ágon összesen ~4 A, plusz a vezérlő saját fogyasztása. A 12 V-os tápegység legyen ennél erősebb (célszerűen legalább 5 A).

**Megjegyzések:**
- A relék kontaktusai a **hálózati feszültséget (230 V)** is kapcsolhatják: ezt a bekötést csak szakember végezze, megfelelő szigetelés és érintésvédelem mellett. A 12 V-os (kisfeszültségű) és a 230 V-os rész legyen fizikailag elválasztva.
- A **meghajtó áramkörök** (a MOSFET-ek és a relé-tranzisztorok, amelyek az ESP32 3,3 V-os jelét 12 V-ra erősítik) típusa a használathoz **nem szükséges**, ezért a dokumentum nem is sorolja fel. Csak akkor lenne fontos, ha valaki a panelt módosítaná.
- A forráskód kommentjei a kapcsolóbemenetek felhúzását egyes helyeken „10 kΩ → 5 V"-nak, a hőmérő-felhúzást „2,2 kΩ → 3,3 V"-nak írják. Ezt a kapcsolási rajz alapján érdemes egyszer egységesen rögzíteni.

---

## 17. Korlátok és ismert tulajdonságok

- **PWM-felbontás:** 8 bit; a legalacsonyabb LED-fényerőknél a lépcsők láthatók lehetnek.
- **PT100 és 100 kΩ-os NTC** a fix 2,2 kΩ-os felhúzóval nem mérhető.
- **DHT11:** egész fok és egész százalék pontosság.
- **Közeledés távolsága becsült** (RSSI), nem pontos mérés.
- **Értesítés az appon át** csak akkor érkezik, ha a telefon BLE-kapcsolatban van az eszközzel; távoli értesítéshez MQTT / Home Assistant kell.
- **MQTT titkosítatlan** (TLS nélkül).
- **Egy telefon csatlakozik egyszerre** az eszközhöz (BLE).
- **A kapcsoló-logika és a termosztát** módfüggő: a 4. módban nincs termosztát, a 0–2. módban nincs kapcsoló-logika (ez szándékos védelem).
- **Új partíciós tábla** csak USB-s flash-eléssel kerül fel; azután a firmware OTA-val frissíthető.
- **Az app iOS/MacCatalyst/Windows célja** a projektben szerepel, de nincs ellenőrizve; a támogatott és tesztelt platform az **Android**.
