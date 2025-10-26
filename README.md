
# Buy My House — Backend (API + Functions) 

A fully dockerized, **backend-only** implementation of the “Buy My House” assignment.  
No frontend is required. Interact via HTTP (curl/PowerShell) to create mortgage applications, generate a PDF offer, and download it.

- **C# Minimal API** (`/applications`, `/applications/{id}/status`)
- **Azure Functions (isolated)**:
  - `POST /api/offer/generate` – create a PDF offer for an application
  - `GET  /api/offer/download` – stream the generated PDF (no SAS required)
  - `GET  /api/offer/link`     – return a **time-limited SAS** link (Azurite)
  - `GET  /api/debug/deps`     – dependency/health diagnostics
  - `GET  /api/debug/queue/peek` – simple queue visibility
  - `EmailSenderQueue` (queue-trigger) – dev/no-op email
  - (Timer function present for batch-style processing if desired)
- **Data**: Cosmos DB (emulator) for write model, SQL Server for read model (CQRS), Azure Storage (Azurite) for PDFs, Storage Queue for background work
- **PDF**: QuestPDF (Community license mode set in code)

---

## Architecture (CQRS + cloud databases)

**Write model** → Cosmos DB container `applications` (partition key configured in bootstrapper; default `/id`)  
**Read model**  → SQL Server DB `BuyMyHouse` (light tables for status/reporting)  
**Documents**   → Blob container `documents` (`offers/{applicationId}.pdf`)  
**Messaging**   → Storage Queue `emails` (decouples processing)  
**Processing**  → Azure Functions generate the PDF, store it to blob, and update the read model

---

## Quick Start (Docker)

```bash
docker compose up -d --build
````

Local endpoints:

* **API**: `http://localhost:8080`
* **Functions (HTTP)**: `http://localhost:7071`
* **Cosmos Explorer**: `https://localhost:8081/_explorer/index.html` *(self-signed)*

---

## Configuration (defaults are set)

These are already wired via Docker for local dev. Override with environment variables if needed:

```
# shared
ConnectionStrings__Storage=UseDevelopmentStorage=true
ConnectionStrings__Sql=Server=sql;Database=BuyMyHouse;User Id=sa;Password=Your_strong_Password123;TrustServerCertificate=true;

# functions + api
Storage__DocumentsContainer=documents
Storage__PublicBlobHost=localhost
Messaging__QueueName=emails

# functions (cosmos emulator)
Cosmos__Endpoint=https://cosmos:8081
Cosmos__Key=<cosmos emulator master key>
```

---

## End-to-End Smoke Test (WSL)


```bash
# 0) verify Functions dependencies are wired
curl -s http://localhost:7071/api/debug/deps | jq .

# 1) Create a mortgage application (ListingId must be a valid GUID)
LISTING_ID="11111111-1111-1111-1111-111111111111"

cat >/tmp/app.json <<EOF
{
  "AgencyId": "agency-001",
  "ListingId": "$LISTING_ID",
  "ApplicantEmail": "alice@example.com",
  "FullName": "Alice Buyer",
  "AnnualIncome": 85000,
  "DownPayment": 45000
}
EOF

APPID=$(
  curl -s -X POST http://localhost:8080/applications \
    -H "Content-Type: application/json" \
    --data-binary @/tmp/app.json \
  | sed -E 's/.*"id":"([^"]+)".*/\1/'
)
echo "APPID=$APPID"

# 2) Status should be Processing
curl -s "http://localhost:8080/applications/$APPID/status" | jq .

# 3) Generate the offer for THIS application
curl -s -i -X POST http://localhost:7071/api/offer/generate \
  -H "Content-Type: application/json" \
  -d '{"ApplicationId":"'"$APPID"'","AgencyId":"agency-001"}'

# 4) Poll status until OfferReady
for i in {1..12}; do
  curl -s "http://localhost:8080/applications/$APPID/status" | jq .
  sleep 1
done

# 5A) Download the PDF directly
curl -L "http://localhost:7071/api/offer/download?id=$APPID&agencyId=agency-001" \
  -o /mnt/c/Users/Public/offer-$APPID.pdf
head -c 4 /mnt/c/Users/Public/offer-$APPID.pdf   # -> %PDF

# 5B) (optional) Get a time-limited SAS link (Azurite)
curl -s "http://localhost:7071/api/offer/link?id=$APPID&agencyId=agency-001" | jq -r .url
```

---

## API & Functions Reference

### API ([http://localhost:8080](http://localhost:8080))

* **POST** `/applications`
  **Body**:

  ```json
  {
    "AgencyId": "agency-001",
    "ListingId": "11111111-1111-1111-1111-111111111111",
    "ApplicantEmail": "alice@example.com",
    "FullName": "Alice Buyer",
    "AnnualIncome": 85000,
    "DownPayment": 45000
  }
  ```

  **Returns**: `{ "id": "<GUID>", ... }`

* **GET** `/applications/{id}/status`
  **Returns**

  ```json
  {
    "applicationId": "<id>",
    "status": "Processing|OfferReady",
    "offerBlobName": "offers/<id>.pdf",
    "lastUpdatedUtc": "..."
  }
  ```

### Functions ([http://localhost:7071](http://localhost:7071))

* **POST** `/api/offer/generate`
  Body: `{"ApplicationId":"<id>", "AgencyId":"agency-001"}`
  Returns: processed summary (or "Offer already generated.")

* **GET** `/api/offer/download?id=<id>&agencyId=agency-001`
  Streams the PDF (no SAS required).

* **GET** `/api/offer/link?id=<id>&agencyId=agency-001`
  Returns a **short-lived SAS URL** (Azurite).

* **GET** `/api/debug/deps`
  Shows service wiring + health (blob/queue/cosmos/sql/pdf).

* **GET** `/api/debug/queue/peek`
  Shows queue depth; returns base64 of head message (if present).

---

## Data Stores (Local Dev)

* **Cosmos DB emulator**

  * Explorer: `https://localhost:8081/_explorer/index.html`
  * Database: `mortgage`
  * Container: `applications` (partition key configured in bootstrapper; default `/id`)

* **SQL Server**

  * DB: `BuyMyHouse` (initialized by SQL script on startup)
  * Login: `sa / Your_strong_Password123` *(local only)*

* **Azurite (Storage)**

  * Blob endpoint: `http://localhost:10000/devstoreaccount1`
  * Container: `documents`
  * Offers stored at: `offers/{applicationId}.pdf`
  * Queue: `emails`

---

## Moving to Azure (later)

Swap env vars; no code changes required:

* **Storage** (Azure Storage)
  `ConnectionStrings__Storage=DefaultEndpointsProtocol=https;AccountName=...;AccountKey=...;EndpointSuffix=core.windows.net`
  Remove `Storage__PublicBlobHost`.

* **Cosmos DB (cloud)**
  `Cosmos__Endpoint=https://<account>.documents.azure.com:443/`
  `Cosmos__Key=<primary-key>`
  Remove the local TLS bypass in Functions `Program.cs`.

* **Optional**: switch to Service Bus + SendGrid by adjusting DI and env vars for cloud.

---

## Project Structure

```
.
├─ Api/
│  ├─ Program.cs
│  ├─ appsettings.json (+ .Development.json)
│  ├─ Dockerfile
│  └─ ...
├─ Functions/
│  ├─ Program.cs
│  ├─ OfferGeneratorHttp.cs
│  ├─ OfferDownloadHttp.cs
│  ├─ OfferLinkHttp.cs
│  ├─ QueuePeekHttp.cs
│  ├─ DebugDepsHttp.cs
│  ├─ EmailSenderQueue.cs
│  ├─ host.json
│  ├─ appsettings.json (+ .Development.json)
│  ├─ Dockerfile
│  └─ ...
├─ Domain/
│  └─ (interfaces + domain models)
├─ Infrastructure/
│  ├─ CosmosApplicationsStore.cs
│  ├─ SqlStores.cs
│  ├─ OffersBlobStore.cs
│  ├─ OfferPdfGenerator.cs
│  ├─ DevEmailSender.cs
│  └─ ...
├─ sql/
│  └─ init.sql
├─ docker-compose.yml
└─ README.md
```

---
