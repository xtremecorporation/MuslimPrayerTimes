# Control panel, telemetry, cache — ব্যবস্থা

## Control panel
`panel/` folder-এ Cloudflare Worker + D1 panel (zero-cost free tier)।
Deploy ধাপ `panel/README.md`-তে। Deploy-এর পর Worker URL
`src/App/AppInfo.cs`-এর `PanelBaseUrl`-এ বসালেই:

- Banner/notification ও Muslim Player category/item panel থেকে সরাসরি
  sync হবে (অ্যাপ ৬০ সেকেন্ড পরপর ETag দিয়ে check করে, cache-এ আটকায় না)।
- দেশ/শহর/ভাষা targeting panel থেকেই: বাংলাদেশে বাংলা content, অন্য
  দেশে তাদের ভাষা — অ্যাপ নিজের দেশ/শহর/ভাষা মিলিয়ে শুধু প্রযোজ্য
  category/item/banner দেখায়।
- নাম-পরিচয়হীন সংখ্যা panel-এ যাবে: মোট install, active user,
  দেশ/শহর, সময়ভিত্তিক traffic, version, Muslim Player ব্যবহার, crash।
  Settings → General থেকে বন্ধ করা যায়। ব্যক্তিগত তথ্য কখনো যায় না।

Panel deploy না হওয়া পর্যন্ত অ্যাপ GitHub catalog থেকেই চলে, telemetry যায় না।

## Plugin-ধাঁচের content ও cache
Installer হালকা: আজান/তিলাওয়াত/বয়ান সব catalog থেকে, যার যেটা লাগবে
শুধু সেটাই download হবে। Panel-এ ছোট item-এ `cache: true` দিলে
(সর্বোচ্চ ২০ MB/file) অ্যাপ background-এ নীরবে save করে রাখে, খুললেই
সঙ্গে সঙ্গে চলে। মোট cache সর্বোচ্চ ২০০ MB, পুরনো নিজে মুছে যায়,
একটা করে file নামে যাতে অ্যাপ ধীর না হয়। Settings → General-এ
বন্ধ/মুছার পছন্দ আছে।
