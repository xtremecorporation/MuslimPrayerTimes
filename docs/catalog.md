# Sound & Language Catalog — কীভাবে কাজ করে

Rayhan-এর শর্ত (২০২৬-১২-২৯): শব্দ যোগ/সরানো যাবে GitHub-এ push করলেই,
কোড বদল বা অ্যাপ update ছাড়াই।

## কোথায় থাকে

Repo-র `catalog/` folder-এ:

- `catalog/catalog.json` — সব শব্দ ও language pack-এর তালিকা
- `catalog/sounds/*.wav|mp3` — শব্দের file
- `catalog/languages/<code>.json` — ভাষার অনুবাদ pack

অ্যাপ চালুতে ও দিনে একবার catalog file-টা GitHub থেকে সরাসরি download
ঠিকানা দিয়ে পড়ে (GitHub API নয়, rate limit নেই), cache করে রাখে।
Internet না থাকলে শেষ cache / অ্যাপের ভেতরের bundled তালিকা চলে।

## catalog.json-এর গঠন

```json
{
  "version": 1,
  "updated": "2026-12-29",
  "sounds": [
    {
      "id": "adhan-makkah",
      "category": "adhan",
      "names": { "en": "Makkah", "bn": "মক্কা" },
      "file": "sounds/adhan-makkah.mp3",
      "sha256": "<file-এর SHA-256 hash>",
      "size": 1234567,
      "durationSec": 210.5,
      "bundled": false,
      "credit": "Recording credit / উৎস",
      "license": "কোন অধিকারে ব্যবহার হচ্ছে"
    }
  ],
  "languages": [
    { "code": "ur", "name": "اردو", "file": "languages/ur.json",
      "sha256": "...", "version": 1 }
  ]
}
```

Category: `adhan`, `fajr-adhan`, `reminder`, `iqamah`, `notification`।

## নতুন শব্দ যোগ করা (আমাদের কাজ)

1. Recording-এর অধিকার যাচাই করো (কে রেকর্ড করেছে, ব্যবহারের অনুমতি)।
2. File-টা `catalog/sounds/`-এ রাখো, নাম দাও যেমন `adhan-<নাম>.mp3`।
3. `catalog.json`-এ entry যোগ করো — নাম (ভাষা অনুযায়ী), category,
   hash (`sha256sum <file>`), আকার, কৃতিত্ব, license।
4. GitHub-এ push করো। ব্যস — ব্যবহারকারীদের অ্যাপে settings-এর শব্দের
   তালিকায় নতুন নামটা নিজে থেকে দেখাবে। বাছলে শুধু ওই file-টাই নামবে,
   hash মিলিয়ে যাচাই হয়ে তারপর বাজবে।

## শব্দ সরানো

`catalog.json` থেকে entry মুছে push করলেই তালিকা থেকে সরে যাবে।
কারো বাছাই করা শব্দ সরানো হলে অ্যাপ নিজে bundled default শব্দে ফিরে
যাবে — আজান কখনো বন্ধ থাকবে না। নামানো file ব্যবহারকারী চাইলে
settings থেকে মুছতে পারবে।

## Bundled default

Makkah/Madinah আজান অ্যাপের ভেতরে bundle আছে, যাতে internet ছাড়াও
চলে। মূল Mac repo-র recording অধিকার অনিশ্চিত বলে নেওয়া হয়নি;
পরিবর্তে Wikimedia Commons-এর CC BY 3.0 recording নেওয়া হয়েছে
(Makkah: Seyfula Islam; Madinah: ejaz215), কৃতিত্ব catalog ও
`NOTICE.md`-তে আছে। ফজরের আলাদা আজানের অধিকার-পরিষ্কার recording
এখনো পাওয়া যায়নি বলে সেখানে নিজেদের বানানো placeholder সুর আছে।
বিস্তারিত: `docs/sound-rights.md`।
