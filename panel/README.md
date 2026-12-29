# Muslim Prayer Times — Control Panel

একটাই Cloudflare Worker + D1 database। কোনো build step নেই, plain JavaScript।
Panel থেকে যা করা যায়:

- **ঘোষণা পাঠানো/মোছা** — banner (Home carousel) বা notification (Windows, একবার),
  দেশ/শহর/ভাষা targeting, শুরু-শেষের সময়সূচি, ছবি, button, link।
- **Muslim Player** — category (quran / audio-list), কারি (reciter), item যোগ/মোছা,
  প্রতিটিতে targeting, credit, license।
- **ব্যবহারের হিসাব** — মোট install, শেষ ৫ মিনিটে active user, দেশ/শহর অনুযায়ী user,
  ঘণ্টা/দিনভিত্তিক traffic, version ও ভাষা বণ্টন, কারি/সূরা/item ব্যবহার, crash তালিকা।

অ্যাপ `GET /catalog.json` থেকে ঘোষণা ও player category নেয় (অ্যাপ নিজের catalog-এর
সঙ্গে merge করে; `sounds`/`languages` এখানে খালি থাকে)। Telemetry anonymous —
শুধু random `installId`, version, ভাষা, দেশ, শহর; কোনো ব্যক্তিগত তথ্য নয়।

## File

| File | কাজ |
|---|---|
| `src/worker.js` | পুরো Worker: public catalog, telemetry, login, admin API, panel UI |
| `wrangler.toml` | Worker config, D1 binding (`DB`) |
| `schema.sql` | D1 table: `installs`, `events`, `crashes`, `content` |

## Deploy ধাপ (একবারই)

দরকার: একটা **free Cloudflare account** আর PC-তে **Node.js** (wrangler চালাতে)।

```powershell
cd panel
npx wrangler login
```

1. **D1 database তৈরি করো** (free):

   ```powershell
   npx wrangler d1 create muslim-prayer-times-panel
   ```

   Output-এ `database_id = "..."` আসবে — সেটা কপি করে `wrangler.toml`-এর
   placeholder `database_id`-এর জায়গায় বসাও।

2. **Schema প্রয়োগ করো:**

   ```powershell
   npx wrangler d1 execute muslim-prayer-times-panel --remote --file=./schema.sql
   ```

3. **Secret বসাও** (password code-এ বা git-এ কখনো নয়; command চালালে wrangler
   নিজে মান চাইবে):

   ```powershell
   npx wrangler secret put PANEL_PASSWORD
   npx wrangler secret put SESSION_SECRET
   ```

   - `PANEL_PASSWORD` — panel login-এর password, নিজে ঠিক করে শক্ত একটা দাও।
   - `SESSION_SECRET` — লম্বা random লেখা (যেমন password generator দিয়ে ৪০+ অক্ষর)।
     এটা বদলালে আগের সব login session বাতিল হয়ে যাবে, আর কিছু নয়।

4. **Deploy করো:**

   ```powershell
   npx wrangler deploy
   ```

   শেষে URL আসবে, যেমন `https://muslim-prayer-times-panel.<তোমার-subdomain>.workers.dev`।

5. **অ্যাপে URL বসাও:** অ্যাপের `AppInfo.PanelBaseUrl`-এ ওই Worker URL বসিয়ে
   নতুন version release করো। তারপর অ্যাপ নিজে থেকেই:
   - `<PanelBaseUrl>/catalog.json` থেকে ঘোষণা ও player category নেবে,
   - `<PanelBaseUrl>/api/telemetry`-তে anonymous install/heartbeat/player/crash পাঠাবে।

6. **Panel খোলো:** browser-এ Worker URL খুলে `PANEL_PASSWORD` দিয়ে login করো।

> প্রথমবার panel খালি থাকবে — Muslim Player-এর quran category ও কারিগুলো panel থেকে
> যোগ করে দাও (catalog.json-এর বর্তমান কারি: Mishary Alafasy, Abdul Basit Murattal,
> Abdullah Basfar; URL template-এ `{surah}` থাকে), নাহলে অ্যাপ merge করার সময়
> panel-এর খালি তালিকাই প্রাধান্য পেতে পারে — অ্যাপের merge নিয়ম অনুযায়ী যাচাই করে নাও।

## Endpoint

| Method ও path | কার জন্য | কাজ |
|---|---|---|
| `GET /catalog.json` | Public (অ্যাপ) | পুরো catalog document; `Cache-Control: no-store`, ETag/`If-None-Match` → 304 |
| `POST /api/telemetry` | Public (অ্যাপ) | `{installId, event: install\|heartbeat\|player\|crash, version, language, country, city, data}` — 16 KB সীমা, install প্রতি মিনিটে ৬০ event সীমা |
| `GET /` | Admin | Panel UI |
| `POST /api/login` / `POST /api/logout` / `GET /api/me` | Admin | HMAC session cookie (৭ দিন, HttpOnly) |
| `GET /api/admin/stats` | Admin | সব হিসাব একসঙ্গে |
| `GET\|PUT\|POST /api/admin/announcements`, `DELETE /api/admin/announcements/:id` | Admin | ঘোষণা CRUD |
| `GET\|PUT\|POST /api/admin/player-categories`, `DELETE /api/admin/player-categories/:id` | Admin | Player category CRUD (কারি/item ভেতরে) |

Player ব্যবহারের হিসাবের জন্য অ্যাপ telemetry-তে পাঠাবে
`data: { categoryId, reciterId, surah, itemId, action }` (যেটা প্রযোজ্য);
crash-এর জন্য `data: { message, stack }`।

## খরচ — zero-cost free tier

Cloudflare Workers free plan-এ প্রতিদিন ১,০০,০০০ request ফ্রি; D1 free plan-এ
প্রতিদিন ৫০ লাখ row read, ১ লাখ row write আর ৫ GB storage ফ্রি (সীমা Cloudflare
মাঝে মাঝে বদলাতে পারে, deploy-এর সময় dashboard-এ দেখে নাও)। এই অ্যাপের
catalog check (১৫ মিনিট পরপর) ও heartbeat-এর হিসাবে হাজার হাজার user পর্যন্ত
free tier-এর ভেতরেই থাকার কথা। কোনো paid service লাগে না; সীমা পার হলে
Worker থেমে যাবে, bill আসবে না (free plan-এ card-ই লাগে না)।

## Local test (ঐচ্ছিক)

```powershell
npx wrangler d1 execute muslim-prayer-times-panel --local --file=./schema.sql
# panel/.dev.vars file-এ local secret (git-এ যাবে না, .gitignore-এ আছে):
#   PANEL_PASSWORD=...
#   SESSION_SECRET=...
npx wrangler dev
```
