# Uninstall — পর্দা ও thank-you page

Uninstall-এর প্রথম পর্দা অ্যাপের native theme-এ সাজানো (brand সবুজ header,
সোনালি লেখা, ধন্যবাদ/বিদায় বার্তা), basic Inno চেহারা নয়। সেখানে
settings/download করা শব্দ/save করা তিলাওয়াত রাখা (default) বা মুছে ফেলার
পছন্দ থাকে। তারপর Inno-র অগ্রগতি পর্দায় Velopack layout ও shortcut/registry
পরিষ্কার হয়।

## Thank-you link (জায়গা তৈরি, পেজ পরে)

- **Link:** https://xtcorp.pro.bd/muslim-prayer-times/thank-you
- Constant: `AppInfo.UninstallThankYouUrl` (অ্যাপ) এবং
  `installer/PrayerTimes.iss`-এ `UninstallThankYouUrl` — দুটো একই রাখতে হবে।
- Interactive uninstall সফলভাবে শেষ হলে browser-এ এই link খোলে
  (`DeinitializeUninstall`)। Silent uninstall-এ খোলে না।
- **Website-এ পেজটা এখনো বানানো হয়নি** — Rayhan পরে বানাবে। পেজ বানানোর
  সময় এই পথটাই ব্যবহার করতে হবে: `/muslim-prayer-times/thank-you`।
