# আজান ও শব্দের অধিকার যাচাই

তারিখ: ২০২৬-১২-২৯

## সিদ্ধান্ত (আগে পড়ুন)

**মূল Mac repo-র আজান file bundle করা যাবে না — অধিকার অনিশ্চিত।**

কারণ তিনটি:
1. Repo-তে audio file-এর উৎস, রেকর্ডকারী বা আলাদা license-এর কোনো
   উল্লেখ নেই। শুধু file দুটির নাম ও বাজানোর পদ্ধতি লেখা আছে।
2. কোডের MIT license মানেই ভেতরে থাকা তৃতীয় পক্ষের recording-এর
   অধিকারও MIT — এমন ধরে নেওয়া যায় না। Recording-এর অধিকার
   রেকর্ডকারীর; তিনি MIT-তে দিয়েছেন এমন প্রমাণ নেই।
3. **Makkah ও Madinah নামের file দুটি হুবহু একই file** — দুটোর আকার
   একই (৩,৬১৮,২০৬ byte) এবং Git blob hash একই
   (`9d9560f4e80f1def1c829de5091a64d79135d13b`)। অর্থাৎ দুটি আলাদা
   কণ্ঠের দাবি এই repo-র বর্তমান অবস্থায় সত্য নয়; একটি recording-ই
   দুই নামে আছে। কোন জায়গার recording, কে করেছেন — অজানা।

একই কথা ছোট শব্দ দুটির ক্ষেত্রেও: `takbir.caf` (৭৯৪,১৬৯ byte) ও
`soft-chime.caf` (১১৬,৯৯২ byte)-এর উৎস/license repo-তে লেখা নেই।
এগুলোও bundle করা যাবে না — অধিকার অনিশ্চিত।

## Mac repo-তে যা পাওয়া গেছে (যাচাই করা)

- `PrayerTimes/Resources/Adhan/adhan-makkah.m4a` ও `adhan-madinah.m4a`
  — উপরের মতো একই file, দুই নামে
- `PrayerTimes/Resources/Sounds/takbir.caf`, `soft-chime.caf`
- দুই folder-এর README-তে শুধু কোন file কোন setting-এর সঙ্গে মেলে ও
  বাজানোর পদ্ধতি (in-process player, notification-এর ৩০ সেকেন্ড সীমা)
  লেখা; উৎস/কৃতিত্ব/license-এর উল্লেখ নেই
- Repo-র LICENSE: MIT, © 2026 Tareq Hasan — audio নিয়ে আলাদা কথা নেই
- Code search-এ audio credit/উৎস সংক্রান্ত কিছু পাওয়া যায়নি

সম্ভাবনা: file দুটি placeholder হিসেবে একই recording দুই নামে রাখা,
আসল দুটি কণ্ঠ পরে বসানোর কথা ছিল। যাই হোক, প্রমাণ ছাড়া ব্যবহার নয়।

## অধিকার-পরিষ্কার বিকল্প (সুপারিশ)

নিচের recordingগুলো Wikimedia Commons-এ স্পষ্ট licenseসহ আছে;
প্রতিটির মূল পৃষ্ঠা থেকে যাচাই করা বা একাধিক স্বতন্ত্র সূত্রে মিলেছে।
Bundle/catalog-এ তোলার আগে মূল পৃষ্ঠা আবার খুলে license, লেখক ও
file-এর বর্তমান অবস্থা যাচাই করতে হবে এবং About/catalog-এ কৃতিত্ব
রাখতে হবে।

### Makkah (Masjid al-Haram)
- "Adhan, Great Mosque of Mecca - Jan 21, 2013" — Seyfula Islam
- License: **CC BY 3.0** (YouTube-এর Creative Commons option থেকে
  আমদানি; Commons পৃষ্ঠায় attribution শর্ত স্পষ্ট)
- URL: https://commons.wikimedia.org/wiki/File:Adhan,_Great_Mosque_of_Mecca_-_Jan_21,_2013.webm
- আকার/দৈর্ঘ্য: video ৩ মিনিট ১৭ সেকেন্ড, ৮.৯৩ MB; audio অংশ বের করে
  trim/normalize করতে হবে (পরিবর্তনের উল্লেখ কৃতিত্বে থাকবে)
- সতর্কতা: ভিড়ের শব্দ/শুরুর অংশ থাকতে পারে; মান শুনে যাচাই দরকার

### Madinah (Masjid an-Nabawi)
- "Call to prayer from the Prophet's Mosque" — ejaz215 (Freesound থেকে)
- License: **CC BY 3.0** (Commons পৃষ্ঠায় attribution শর্ত স্পষ্ট)
- URL: https://commons.wikimedia.org/wiki/File:33937_ejaz215_call-to-prayer-from-the-prophet-s-mo.ogg
- আকার/দৈর্ঘ্য: ৩ মিনিট ৭ সেকেন্ড, ২.৮৪ MB (OGG)
- সতর্কতা: মূল Freesound পৃষ্ঠার license-এর সঙ্গে মিলিয়ে দেখা ভালো

### বাড়তি কণ্ঠ (catalog-এর জন্য)
- "Beautiful adhan" — Adam-synagda, **CC0 1.0** (নিজের কাজ, public
  domain dedication; কৃতিত্ব বাধ্যতামূলক নয়)
  https://commons.wikimedia.org/wiki/File:Beautiful_adhan.ogg
  (২ মিনিট ৩৪ সেকেন্ড, ১.১৭ MB)
- "The Adhan - Muslim Call to Prayer - Aaqib Azeez" — Atcovi,
  **CC BY-SA 4.0** (share-alike: সম্পাদিত recording একই license-এ
  দিতে হবে; catalog-এ রাখলে সেই শর্ত মানতে হবে)
  https://commons.wikimedia.org/wiki/File:The_Adhan_-_Muslim_Call_to_Prayer_-_Aaqib_Azeez.mp3
- Freesound-এ CC0/CC BY আজান আরও আছে (যেমন Marrakech, Ternate,
  Istanbul-এর field recording)। সতর্কতা: Freesound-এ CC0 লেখা থাকলেও
  কেউ অন্যের YouTube video থেকে তুলে দিলে সেই দাবি টেকে না — প্রতিটি
  file-এর বর্ণনা পড়ে নিজের recording কিনা যাচাই করতে হবে।

### ছোট শব্দ (takbir / chime / notification)
- Mac repo-র file নয়। বিকল্প: CC0/CC BY takbir clip Commons/Freesound
  থেকে যাচাই করে নেওয়া, অথবা নিজেরা তৈরি করা (synthesized chime
  নিজেদের বানালে অধিকার সম্পূর্ণ নিজেদের — soft chime-এর জন্য এটাই
  সবচেয়ে পরিষ্কার পথ)
- ফজরের আলাদা আজান ("আসসালাতু খাইরুম মিনান নাউম"সহ): **পাওয়া গেছে
  ও catalog-এ তোলা হয়েছে (২০২৬-১২-২৯ যাচাই)** —
  "Eid al-Fitr Fajr azan at Malmö Mosque - 19 August 2012",
  Islamic Center Malmö (মুয়াজ্জিন Besim Azemi)
  - License: **CC BY 3.0** (YouTube-এর Creative Commons option থেকে
    আমদানি; Commons পৃষ্ঠায় attribution "Islamic Center Malmö" স্পষ্ট,
    YouTubeReviewBot ২০২০-০২-১২ তারিখে license যাচাই করেছে)
  - URL: https://commons.wikimedia.org/wiki/File:Eid_al-Fitr_Fajr_azan_at_Malm%C3%B6_Mosque_-_19_August_2012.webm
  - মূল file: video ৪ মিনিট ৮ সেকেন্ড, ৭৪.৭৫ MB; audio অংশ বের করে
    loudness-normalize করে `catalog/sounds/adhan-fajr-malmo.mp3`
    (১২৮ kbps MP3, ২৪৭.৫৫ সেকেন্ড) করা হয়েছে — পরিবর্তনের উল্লেখ
    catalog credit ও `NOTICE.md`-তে আছে
  - ফজরের বাড়তি বাক্য ("আসসালাতু খাইরুম মিনান নাউম") এই recording-এ
    আছে বলে একাধিক স্বতন্ত্র প্রকল্পের যাচাইয়ে নিশ্চিত (একটি প্রকল্প
    পুরো recording শুনে ফজরের বাক্যসহ গ্রহণ করেছে); নিজে শুনে যাচাই
    এখনো বাকি — Rayhan-এর শোনা অনুমোদন লাগবে
  - আগের placeholder সুর catalog তালিকা থেকে সরানো হয়েছে; wav file-টা
    আপাতত fallback হিসেবে রাখা আছে, অ্যাপের কোডে default id
    `adhan-fajr-malmo` বসলে সেটাও সরানো যাবে

## নিয়ম (catalog-এর প্রতিটি শব্দের জন্য)

1. প্রতিটি শব্দের সঙ্গে থাকবে: নাম, category, file, আকার, hash,
   **উৎসের URL, রেকর্ডকারী/লেখক, license-এর নাম ও link, করা
   পরিবর্তনের উল্লেখ** (পরিকল্পনার catalog কাঠামোর সঙ্গে মিলিয়ে)
2. License না থাকা বা উৎস অজানা recording catalog-এ উঠবে না —
   "সবাই ব্যবহার করে" বা অন্য app-এ আছে, এটা প্রমাণ নয়
3. CC BY হলে কৃতিত্ব app-এর About ও শব্দ বাছাইয়ের পর্দায় দেখাতে হবে;
   CC BY-SA হলে সম্পাদিত file একই license-এ দিতে হবে; CC0 হলে
   কৃতিত্ব ঐচ্ছিক হলেও দেওয়া হবে
4. Bundled default (Makkah/Madinah) হিসেবে উপরের CC BY 3.0 দুটি
   ব্যবহার করা যাবে, কৃতিত্বসহ; মান শুনে Rayhan-এর অনুমোদন লাগবে
5. ব্যবহারকারীর নিজের audio file বসানোর সুবিধা (পরিকল্পনা) অধিকারের
   দায় ব্যবহারকারীর নিজের — app শুধু বাজাবে, বিতরণ করবে না

## অযাচাই

- Mac repo-র recording আসলে কোথা থেকে এসেছে (লেখককে জিজ্ঞেস না করে
  জানা যাবে না; চাইলে GitHub issue দিয়ে জিজ্ঞেস করা যেতে পারে —
  সিদ্ধান্ত Rayhan-এর)
- উপরের Commons recordingগুলোর শব্দের মান (শুনে যাচাই হয়নি;
  ফজরের Malmö recording-এর ক্ষেত্রেও Rayhan-এর শোনা বাকি)
- Madinah recording-এর মূল Freesound পৃষ্ঠার বর্তমান license অবস্থা
