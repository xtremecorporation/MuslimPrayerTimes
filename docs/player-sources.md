# Muslim Player — source ও অনুমতি

Muslim Player-এর category/reciter/item আসে `catalog/catalog.json`-এর
`playerCategories` থেকে। GitHub-এ নতুন category বা item যোগ করে push করলেই
অ্যাপে automatic দেখাবে — code বদল বা app update লাগবে না।

## Quran তিলাওয়াতের source

- **Source:** AlQuran Cloud (Islamic Network) audio CDN —
  `https://cdn.islamic.network/quran/audio-surah/128/{edition}/{surah}.mp3`
- **অনুমতি যাচাই (2026-12-29):** https://alquran.cloud/terms-and-conditions
  অনুযায়ী website/API/audio CDN সম্পূর্ণ ফ্রি, account/key লাগে না, এবং
  "You may stream, embed and download the recitations for personal and
  educational use." তিলাওয়াতের copyright কারিদের কাছেই থাকে; commercial
  product-এ কারি সরাতে বলতে পারেন — এই অ্যাপ noncommercial
  (PolyForm Noncommercial), তবু কোনো কারি আপত্তি করলে catalog থেকে সেই
  reciter সরিয়ে দিলেই অ্যাপ থেকে সরে যাবে।
- **কারি (সূরা-ভিত্তিক file যাচাই করা, 2026-12-29):**
  Mishary Rashid Alafasy (`ar.alafasy`),
  Abdul Basit Abdus-Samad Murattal (`ar.abdulbasitmurattal`),
  Abdullah Basfar (`ar.abdullahbasfar`) — 128 kbps, সূরা ১–১১৪।
- **YouTube থেকে টানা হয় না** — YouTube-এর নিয়মে video থেকে শব্দ আলাদা করে
  নামানো নিষেধ, পথ যেকোনো সময় বন্ধ হতে পারে। Rayhan open-source পথে রাজি।
- Save করা file থাকে `%LocalAppData%\PrayerTimes\MuslimPlayer\`-এ,
  offline শোনা যায়, মুছেও ফেলা যায়।

## নতুন category/item যোগ করা

`catalog.json`-এ `playerCategories`-এ entry যোগ করো:

```json
{
  "id": "duas",
  "kind": "audio-list",
  "order": 2,
  "names": { "en": "Duas", "bn": "দোয়া" },
  "reciters": [],
  "items": [
    { "id": "morning-dua", "names": { "en": "Morning dua" },
      "file": "https://example.org/morning-dua.mp3",
      "credit": "…", "license": "…" }
  ]
}
```

`kind: "quran"` হলে reciter তালিকা + ১১৪ সূরা দেখায়;
`kind: "audio-list"` হলে item তালিকা সরাসরি বাজে/download হয়।
প্রতিটি item/reciter-এর অধিকার যাচাই করে `credit`/`license` লিখতে হবে —
যাচাই না হলে সেই source নয়।
