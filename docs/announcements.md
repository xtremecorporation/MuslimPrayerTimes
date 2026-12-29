# Announcement banner — কীভাবে দেব

Home-এর উপরে বড় banner carousel। Catalog-চালিত: GitHub-এ
`catalog/catalog.json`-এর `announcements`-এ item যোগ করে push করলেই
ব্যবহারকারীদের অ্যাপে দেখাবে (অ্যাপ ১৫ মিনিট পরপর catalog check করে),
item মুছে push করলে সরে যাবে। App update লাগবে না।

## Item-এর গঠন

```json
"announcements": [
  {
    "id": "ramadan-2027",
    "order": 1,
    "titles": { "bn": "রমজান মোবারক", "en": "Ramadan Mubarak" },
    "bodies": { "bn": "সেহরি-ইফতারের সময় Calendar-এ দেখুন।",
                "en": "See Sehri and Iftar times in Calendar." },
    "image": "https://xtcorp.pro.bd/images/ramadan-banner.jpg",
    "buttonLabels": { "bn": "দেখুন", "en": "Open" },
    "link": "https://xtcorp.pro.bd/muslim-prayer-times",
    "startsAt": "2027-02-15T00:00:00+06:00",
    "endsAt": "2027-03-20T23:59:59+06:00",
    "countries": ["BD"],
    "languages": []
  }
]
```

- `id` — প্রতিটা banner-এর আলাদা নাম। User close করলে এই id মনে থাকে,
  সেই banner আর ফিরে আসে না। নতুন ঘোষণায় নতুন id দিতে হবে।
- `image`, `buttonLabels`, `link` — ঐচ্ছিক। ছবি বড় banner ধাঁচের
  (চওড়া ছবি ভালো দেখায়)।
- `startsAt`/`endsAt` — ঐচ্ছিক সময়সীমা।
- `countries` — খালি = সব দেশে; `["BD"]` = শুধু বাংলাদেশে।
- `languages` — খালি = সব ভাষায়।
- একাধিক banner থাকলে carousel-এ পাশাপাশি বদলানো যায় (তীর + dot)।

## Targeting ও ধরন (master notification format)

প্রতিটি item-এ targeting থাকে, অ্যাপ নিজের দেশ/শহর/ভাষা মিলিয়ে শুধু
প্রযোজ্য item দেখায় — পৃথিবীর যেকোনো জায়গার user-এর কাছে পৌঁছায়:

- `type`: `"banner"` (Home-এর বড় banner carousel, close করলে আর আসে না)
  অথবা `"notification"` (Windows notification, একবারই দেখায়)।
- `countries`: দেশের code তালিকা, যেমন `["BD", "IN"]`; খালি = সব দেশ।
- `cities`: শহরের নাম তালিকা, যেমন `["Rajapur", "Dhaka"]`; খালি = সব শহর।
- `languages`: ভাষার code তালিকা; লেখা ভাষা অনুযায়ী `titles`/`bodies`-এ।
- `startsAt`/`endsAt`: সময়সূচি, automatic শুরু-শেষ।

ভবিষ্যতের control panel ঠিক এই format-এই catalog-এ লিখবে, তাই format
বদলানো যাবে না — নতুন field যোগ করা যাবে, পুরনো সরানো যাবে না।
