# macOS → Windows Parity তালিকা

তারিখ: ২০২৬-১২-২৯
মূল প্রজেক্ট: https://github.com/tareq1988/prayer-times-macos (MIT, © Tareq Hasan)
যাচাইয়ের ভিত্তি: repo-র README, CHANGELOG (সর্বশেষ নথিভুক্ত সংস্করণ 0.6.1),
ফাইলের তালিকা এবং Swift source-এ setting/screen-এর নাম ও আচরণের মন্তব্য।
কোড হুবহু নকল করা হয়নি — শুধু feature/setting-এর নাম ও আচরণের তালিকা।
যা source থেকে নিশ্চিত করা যায়নি, তা **অযাচাই** বলে চিহ্নিত।

## মূল কাঠামো

| macOS | Windows রূপ |
|---|---|
| Menu-bar agent (Dock icon নেই, LSUIElement) | System tray agent; মূল window নেই, taskbar-এ স্থায়ী বোতাম নেই |
| `PrayerKit` — UI-ছাড়া হিসাবের core, unit testসহ | `PrayerCore` — একই ভূমিকা, C# class library + Tests |
| SwiftUI app (MenuBarExtra + Settings scene) | WinUI 3 native app (tray + panel flyout + settings window) |
| Liquid Glass (macOS 26), পুরোনোতে material fallback | Mica/Acrylic material; Windows theme (light/dark) অনুসরণ |
| Settings UserDefaults-এ, resilient decode (নতুন field যোগ হলেও পুরোনো setting মুছে যায় না) | Local settings file; একই resilient decode + backup কপি |
| হিসাব সম্পূর্ণ offline, account/tracking/ads নেই | হুবহু একই প্রতিশ্রুতি |
| সময় nearest minute-এ round (truncate নয়) | হুবহু একই নিয়ম; countdown/notification একই minute boundary-তে |

## পর্দা (Screens)

### ১. Menu bar label → Tray icon + tooltip

৭টি label style (নিচে আলাদা বিভাগ)। Windows tray-তে পাশে লম্বা লেখা বসানো
যায় না — পরিকল্পনার একমাত্র OS-জনিত সীমা। প্রতিটি style-এর তথ্য tray
icon-এর ছবি (countdown-এর মিনিট/ঘড়ির সময়), tooltip (নাম + countdown/clock)
ও panel দিয়ে পৌঁছাতে হবে। মসজিদ glyph template icon হিসেবে থাকে।

Countdown-এর অর্থ বাছাই (label style থেকে আলাদা setting):
- **Next prayer** (default): পরের নামাজ শুরু হতে বাকি — "Asr in 40m"
- **Current waqt**: চলমান নামাজের ওয়াক্ত শেষ হতে বাকি — "Asr 40m left";
  সূর্যোদয়→যোহর ফাঁকে (ফরজ ওয়াক্ত নেই) নিজে থেকে next-prayer countdown-এ ফেরে
- বাংলায় দুই mode আলাদা শব্দে: পরের জন্য "পর", চলমানের জন্য "বাকি"
- Countdown এককসহ লেখা ("4h 21m" / "21m"), খালি "1:24" নয়

Windows রূপ: একই দুই mode; tooltip-এ হুবহু একই লেখা, icon-এর ছবিতে
সংক্ষিপ্ত মিনিট, panel-এ পুরো countdown।

### ২. Dropdown panel (menu bar click) → Tray click flyout panel

| উপাদান | Windows রূপ |
|---|---|
| Hero: আজকের তারিখ (বড় হাতের long date) | একই, panel-এর শীর্ষে |
| Hero-র নিচে Hijri তারিখ (Umm al-Qura হিসাব, setting দিয়ে বন্ধ করা যায়) | একই; −২…+২ দিন adjustmentসহ |
| Hero: পরের নামাজের নাম, "in …" countdown, ঘড়ির সময় | একই, live প্রতি সেকেন্ডে হালনাগাদ |
| আজকের ৬টি সময়ের তালিকা: ফজর, সূর্যোদয়, যোহর, আসর, মাগরিব, এশা | একই ক্রম ও নাম |
| পরের নামাজ highlight + পাশে countdown chip | একই |
| পেরিয়ে যাওয়া সময় dimmed | একই |
| প্রতিটি ফরজ নামাজের পাশে ইকামতের সময় (offset থাকলে "· Iqamah …") | একই |
| ঐচ্ছিক Ishraq সারি সূর্যোদয়ের ঠিক পরে (default বন্ধ, কখনো highlight নয়) | একই |
| আজান বাজলে "Stop Adhan" bar | একই; panel-এ + toast-এ Stop action |
| Summary: সক্রিয় calculation method-এর নাম | একই |
| Summary: location (coordinates ৪ দশমিক + timezone) | একই; Windows-এ শহর/জেলার নামও দেখানো যাবে (বাড়তি) |
| Footer: Settings… | একই |
| Footer: Check for Updates… | একই (Velopack) |
| Footer: Quit | একই; tray right-click menu-তেও থাকবে |
| Footer সারিতে hover highlight, native menu ধাঁচ | WinUI flyout-এ একই আচরণ |

অযাচাই: panel-এর হুবহু মাপ/রং/typography (screenshot ছাড়া নিশ্চিত নয়);
Windows-এ পরিকল্পনার premium ধাঁচে সাজানো হবে।

### ৩. Settings window — ৫টি tab

macOS System Settings ধাঁচের toolbar tab: **General, Location & Time,
Calculation, Notifications, Focus Mode**। Windows রূপ: একই ৫টি বিভাগ
WinUI NavigationView/settings পর্দায়, একই ক্রমে। About panel Mac version-এ
আলাদা tab হিসেবে source-এ পাওয়া যায়নি (**অযাচাই/অনুপস্থিত**) — Windows-এ
পরিকল্পনা অনুযায়ী settings-এর নিচে About যোগ হবে (Rayhan-এর নির্দেশ)।

#### ৩.১ General

| Setting | Default | Windows রূপ |
|---|---|---|
| Launch at login | বন্ধ | Windows startup নিবন্ধন toggle |
| Menu bar label style (৭টি থেকে বাছাই) | icon + নাম + countdown | Tray display style বাছাই; প্রতিটির previewসহ |
| Countdown shows (next prayer / current waqt) | next prayer | একই বাছাই |
| Show Ishraq time (panel) | বন্ধ | একই toggle |
| Show Hijri date (panel) | চালু | একই toggle |
| Language: Follow system / English / العربية / Türkçe / বাংলা; বদলালে app relaunch হয় | Follow system | একই; Windows-এ relaunch ছাড়া live বদল হলে তা বাড়তি সুবিধা, আচরণের বাদ নয়। ভাষার তালিকা পরিকল্পনা অনুযায়ী আরও বড় হবে |
| Check for updates automatically | চালু | Velopack auto-check toggle |
| Run setup again (onboarding আবার চালানো) | — | একই বোতাম |

#### ৩.২ Location & Time

| Setting | Default | Windows রূপ |
|---|---|---|
| Location mode: Automatic / Manual | Automatic | একই; Automatic = Windows location (অনুমতি নিয়ে, একবারের detect) |
| Detect my location বোতাম + ব্যাখ্যা লেখা | — | একই |
| Manual: Latitude, Longitude (৪ দশমিক), Elevation (m) | — | একই ক্ষেত্র; সঙ্গে দেশ/শহর/জেলা বাছাই (পরিকল্পনার বাড়তি) |
| Automatic→Manual বদলালে detect করা coordinates বহাল থাকে | — | একই আচরণ বাধ্যতামূলক |
| Master timezone: Follow system / Pick explicitly + zone বাছাই | Follow system | একই; IANA নামে zone তালিকা |
| Auto-detect হলে timezone detect করা জায়গায় lock হয় | — | একই |
| Timezone ও location না মিললে সতর্কবার্তা | — | একই |
| Hijri day adjustment −২…+২, আজকের Hijri তারিখের live previewসহ | ০ | একই |
| Resolved summary (কার্যকর coordinates/timezone read-only) | — | একই |

#### ৩.৩ Calculation

| Setting | Default | Windows রূপ |
|---|---|---|
| Time source: Calculated / Manual (fixed) segmented বাছাই | Calculated | একই |
| Calculation method (১০টি, নিচে তালিকা) | Muslim World League | একই; বাংলাদেশে default Karachi + Hanafi (পরিকল্পনা) |
| Asr (madhab): Standard (Shafiʿi) / Hanafi | Standard | একই; দেশ অনুযায়ী default বসবে |
| High-latitude rule: Automatic (method-এর সুপারিশ) / None / Middle of night / Seventh of night / Angle-based | Automatic | একই ৫টি |
| Auto-detect method from location (দেশ→method; হাতে method বাছলে auto বন্ধ হয়ে যায়, আবার চালু করা যায়) | বন্ধ (onboarding-এ বাছাই) | একই আচরণ; mapping পরিকল্পনা অনুযায়ী সব দেশে বাড়ানো হবে |
| Manual method-এর parameter editor: Fajr angle, Isha angle অথবা Maghrib-এর পর fixed minutes, Sunrise/Maghrib horizon angle, Asr shadow factor (1×/2×), প্রতি নামাজে minute offset | — | একই ক্ষেত্রগুলো |
| Manual (fixed) mode: ৫ ফরজের জামাতের সময় নিজে বসানো (default placeholder: ফজর ০৫:০০, যোহর ১৩:৩০, আসর ১৭:০০, মাগরিব ১৮:৩০, এশা ২০:০০) | — | একই |
| Adhan before jamaat: জামাতের কত মিনিট আগে আজান/reminder (০ = জামাতের সময়েই; range ০–৬০) | ১৫ | একই |
| Follow waqt for Sunrise & windows (manual mode-এও সূর্যোদয় ও ওয়াক্তের সীমানা astronomical রাখা) | চালু | একই |

১০টি calculation method: Diyanet (Turkey), Muslim World League, ISNA
(North America), Umm al-Qura (Saudi Arabia), Egyptian, Karachi,
Moonsighting Committee, JAKIM (Malaysia), Kemenag (Indonesia), Manual।
Diyanet/JAKIM/Kemenag সরকারি timetable-এর সঙ্গে ±১ মিনিটে যাচাই করা বলে
README-তে দাবি; Windows-এ একই যাচাই unit test-এ রাখতে হবে।
Moonsighting adapter ঋতুভিত্তিক সংশোধনের আনুমানিক রূপ — জানা সীমাবদ্ধতা,
Windows-এও নথিভুক্ত থাকবে।

Mac-এর দেশ→method mapping (source থেকে যাচাই): TR→Diyanet, US/CA→ISNA,
SA→Umm al-Qura, EG→Egyptian, PK/IN/BD/AF→Karachi, MY→JAKIM, ID→Kemenag,
GB/IE/NO/SE/FI/DK/IS→MWL, বাকি সব→MWL। Windows-এ এই ভিত্তির ওপর সব দেশের
mapping বাড়ানো হবে (দেখুন `data-sources.md`)।

#### ৩.৪ Notifications

| Setting | Default | Windows রূপ |
|---|---|---|
| Enable notifications (master switch) | চালু | একই; বন্ধ করলে সব scheduled alert মুছে যায় |
| OS permission না থাকলে সতর্কবার্তা + System Settings খোলার বোতাম; permission চাওয়া না হলে sample পাঠানোর prompt | — | Windows notification setting-এর দিকে একই ধাঁচে |
| Send a sample notification বোতাম (আসল নামাজের notification-এর একই লেখা, app logoসহ) | — | একই |
| **Defaults** বিভাগ (সব নামাজে প্রযোজ্য, per-prayer override না থাকলে): Default sound, Play full Adhan audio, Early reminder (মিনিট আগে, ০ = বন্ধ), Iqamah/jamaat offset (মিনিট পরে, ০ = বন্ধ) | শব্দ: Takbir; full Adhan: বন্ধ; reminder: ০; iqamah: ০ | একই কাঠামো; শব্দের তালিকা sound catalog থেকে (পরিকল্পনা) |
| **Per prayer matrix**: প্রতি নামাজে Notify / Adhan / Remind তিনটি toggle | Notify চালু (সূর্যোদয় বন্ধ); Adhan বন্ধ; Remind: যোহর ২০ মিনিট, মাগরিব ১০ মিনিট আগে চালু, বাকি বন্ধ | একই default ও matrix |
| প্রতি নামাজের override drawer: Sound, Early reminder, Iqamah — প্রতিটি "Inherit default (মান)" অথবা নিজের মান | Inherit | একই; inherit-এর কার্যকর মান দেখাতে হবে |
| Remind চালু করলে কার্যকর lead ০ হলে নিজে থেকে ১৫ মিনিট বসে যায় | — | একই আচরণ |
| Sound preview (play/stop বোতাম); Adhan বাছলে preview-তে পুরো আজান বাজে | — | একই |
| সূর্যোদয়ে Adhan/iqamah কখনো নয় | — | একই নিয়ম |
| Offset range ০–৪৫ মিনিট (source-এ যাচাই) | — | একই range |

শব্দের বিকল্প (Mac): None, System default, Soft chime, Takbir,
Adhan — Makkah, Adhan — Madinah। Windows-এ একই ভূমিকা sound catalog-এর
category দিয়ে পূরণ হবে; Makkah/Madinah bundled থাকবে (অধিকার: `sound-rights.md`)।

#### ৩.৫ Focus Mode

| Setting | Default | Windows রূপ |
|---|---|---|
| Enable Focus Mode (নামাজের সময় পুরো screen ঢেকে দেওয়া) | বন্ধ | একই; সব monitor ঢাকতে হবে কিনা **অযাচাই** — Windows-এ সব display ধরে বানানো নিরাপদ |
| Prayer duration (range ২–৪৫ মিনিট) | ১৫ | একই |
| Blur intensity: Low / Medium / High / Opaque (প্রায় নিরেট ঢাকনা) | Medium | একই ৪ ধাপ |
| Trigger on: Obligatory prayers / All prayer times (সূর্যোদয়সহ) / Fajr & Isha only | Obligatory | একই ৩টি |
| Emergency exit: ⌘Esc দিয়ে আগেই বেরোনো | চালু | Windows রূপ: নির্দিষ্ট shortcut (যেমন Ctrl+Esc নয় — Start খোলে; সিদ্ধান্ত দরকার) + overlay-তে দৃশ্যমান Dismiss বোতাম; keyboard layout বদলালেও কাজ করতে হবে |
| Try it for 10 seconds (preview) | — | একই |

Focus overlay পর্দা: রাতের আকাশের gradient, মাঝে নরম আলো, আট-কোণা তারার
জ্যামিতিক pattern; লেখা — "It's time for {নামাজ}", Qur'an-এর আয়াত/হাদিস
(প্রতি block-এ একটি, এলোমেলো বাছাই, সূত্রসহ, app-এর ভাষায়), শেষ হতে বাকি
সময়ের countdown, emergency exit চালু থাকলে Dismiss বোতাম ও shortcut-এর
ইঙ্গিত। Windows রূপ: হুবহু একই উপাদান WinUI overlay window-তে।
অযাচাই: আয়াত/হাদিসের পুরো তালিকা (সংখ্যা ও কোন কোনটি) — source না পড়ে
তালিকা বানানো হয়নি; Windows-এর জন্য নিজস্ব যাচাই করা সংগ্রহ লাগবে।

### ৪. First-launch setup wizard (onboarding)

বামে branded rail (wordmark + ধাপের tracker), ডানে content pane; প্রতিটি
control সরাসরি settings-এ লেখে (মাঝপথে বন্ধ করলেও বাছাই থেকে যায়);
Skip setup, Back, Continue, Get Started, Finish বোতাম। ধাপ:

1. **Welcome** — "Welcome to Prayer Times", তিনটি সুবিধার তালিকা
2. **Location** — Automatic (detect) / Manual (coordinates); location
   permission চাওয়া; "Nothing leaves your Mac" privacy লেখা
3. **Calculation** — Calculated / Manual (fixed); Automatic method /
   Choose method; Asr madhab কার্ড (Standard: Shafiʿi·Mālikī·Ḥanbalī /
   Hanafi: আসর পরে); manual হলে adhan-before-jamaat + জামাতের সময়
4. **Notifications** — enable toggle, permission চাওয়া ও অবস্থা
   (Allowed / Blocked), default sound, full Adhan toggle
5. **Display** — menu bar label style বাছাই (নমুনা previewসহ),
   Hijri date ও Ishraq toggle
6. **Focus** — Focus Mode enable + Trigger on
7. **Done** — "You're all set" সারাংশ (সময়/method/madhab/Focus অবস্থা)

Windows রূপ: একই ধাপ ও আচরণ, তবে পরিকল্পনা অনুযায়ী শুরুতে Country
(পতাকাসহ search) → Language → City/location ধাপ যোগ হবে; Mac-এর ধাপগুলো
তার পরে একই ক্রমে থাকবে। পুরোনো ব্যবহারকারীর upgrade-এ wizard আবার
আসে না; নতুন install-এ একবার আসে — একই নিয়ম।

### ৫. Notification ও আজানের আচরণ

| আচরণ | Windows রূপ |
|---|---|
| তিন ধরনের alert প্রতি নামাজে: নামাজের সময় (entry), আগাম reminder (নিজের lead), ইকামত (offset পরে) — প্রতিটির নিজের শব্দ | Windows toast + in-app audio; একই তিন ধরন |
| আজ ও আগামীকালের rolling schedule; একই (দিন, নামাজ, ধরন) আবার schedule করলে duplicate নয়, replace হয় | একই idempotent scheduler |
| পুরো আজান app-এর ভেতরে বাজে (notification-এর ৩০ সেকেন্ড সীমা এড়াতে), Stop বোতাম panel ও notification action-এ | একই; toast-এ Stop action |
| ছোট শব্দও app নিজে বাজায় (OS notification শব্দ অনির্ভরযোগ্য বলে); System default বাছলে OS-এর শব্দ, None বাছলে নীরব | একই নীতি Windows-এ |
| Adhan বাছলে notification-এ ছোট takbir clip-এর ধারণা, পুরোটা in-app | Windows-এ toast নীরব রেখে in-app পুরো আজান — দ্বৈত শব্দ নয় |
| Permission পাওয়ার পর schedule আবার নিবন্ধন হয় (আগে schedule করা alert হারায় না) | একই |
| Sleep থেকে জাগলে পেরিয়ে যাওয়া নামাজের আজান আবার বাজে না | একই; তবে পরিকল্পনা অনুযায়ী মিস হওয়া নামাজের notification দেখানো হবে (বাড়তি) |
| App Nap-এ timer থামে না — idle থাকলেও ঠিক সময়ে বাজে | Windows-এ background timer/power event দিয়ে একই নির্ভরযোগ্যতা |
| মধ্যরাত পেরোলে ও setting বদলালে সঙ্গে সঙ্গে নতুন হিসাব; পরের নামাজ এশার পর আগামীকালের ফজর | একই |
| Notification-এ app logo attachment | Toast-এ app icon |
| অযাচাই: notification title/body-র হুবহু লেখা প্রতিটি ধরনে | Windows-এ নিজস্ব লেখা, একই তথ্য (নামাজের নাম, সময়, বাকি মিনিট) |

### ৬. ভাষা

English, العربية (Arabic, RTL), Türkçe, বাংলা — সব string localized,
সংখ্যা/তারিখ/নামাজের নামসহ; Hijri মাসের নাম ও যুগ (era) তিন ভাষায়।
Windows রূপ: একই ৪টি অবশ্যই, সঙ্গে পরিকল্পনার বাড়তি ভাষা language pack
হিসেবে; Arabic-তে পুরো UI RTL।

### ৭. Update ব্যবস্থা

| macOS | Windows রূপ |
|---|---|
| Sparkle in-app auto-update, EdDSA-signed release, appcast GitHub-এ | Velopack, GitHub Releases feed (পরিকল্পনা) |
| Panel থেকে Check for Updates… | একই |
| General-এ auto-check toggle | একই |
| বিতরণ: GitHub Releases (.zip) + Homebrew Cask; ad-hoc signed, প্রথম চালুতে Gatekeeper সতর্কতা | Inno Setup installer + Velopack delta update; signing ছাড়া SmartScreen সতর্কতা download page-এ বুঝিয়ে দেওয়া |
| অযাচাই: Sparkle dialog-এর হুবহু লেখা/ধাপ | Velopack-এর নিজস্ব প্রবাহ: পেছনে download, tray থেকে "এখন restart" / "পরে" |

### ৮. ৭টি menu-bar label style → Windows রূপ

| # | macOS style | উদাহরণ | Windows tray রূপ |
|---|---|---|---|
| 1 | Icon only | 🕌 (মসজিদ glyph) | শুধু app/mosque icon; tooltip-এ পরের নামাজ + countdown |
| 2 | Countdown only | "in 21m" | Icon-এর ছবিতে বাকি মিনিট; tooltip-এ "in 21m" |
| 3 | Icon + countdown | 🕌 in 21m | Icon + মিনিটের সংখ্যা ছবিতে; tooltip-এ পুরো লেখা |
| 4 | Name + countdown | "Asr in 4h 21m" | Icon-এর ছবিতে মিনিট; tooltip-এ হুবহু "Asr in 4h 21m" |
| 5 | Icon + name + countdown (default) | 🕌 Asr in 4h 21m | Default style; icon + মিনিট, tooltip-এ পুরো লেখা |
| 6 | Name + clock | "Asr 16:42" | Icon-এর ছবিতে ঘড়ির সময়ের সংক্ষেপ; tooltip-এ "Asr 16:42" |
| 7 | Icon + name + clock | 🕌 Asr 16:42 | Icon + সময়, tooltip-এ পুরো লেখা |

সব style-এই panel-এ পুরো তথ্য থাকে; countdown mode (next/current waqt)
সব countdown style-এ প্রযোজ্য। পরের নামাজ না থাকলে (polar edge case)
শুধু icon থাকে — Windows-এও একই fallback।

## অযাচাই তালিকা (source থেকে নিশ্চিত হয়নি)

- Panel/settings/onboarding-এর হুবহু মাপ, রং, font size, animation
- Notification title/body-র হুবহু লেখা (তিন ধরনেই)
- Focus overlay-র আয়াত/হাদিসের পুরো তালিকা ও সংখ্যা
- Sparkle update dialog-এর লেখা ও ধাপ
- About পর্দা Mac version-এ আছে কিনা (source-এ আলাদা About tab পাওয়া যায়নি)
- Focus Mode সব monitor ঢাকে কিনা
- Widget: Mac-এ পরিকল্পিত কিন্তু তৈরি নয় (milestone-এ "remaining") —
  Windows v1-এ parity-র বাইরে
- Manual parameter editor-এর প্রতিটি ক্ষেত্রের range/step
- Elevation হিসাবের পদ্ধতি (Diyanet-এ elevation term নেই বলে নথিভুক্ত;
  অন্য method-এ কী হয় অযাচাই)
