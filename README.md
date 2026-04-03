# LabRad Processor

A serverless pipeline for ingesting, parsing, validating, and storing HL7 v2 lab and radiology result messages (ORU^R01) on AWS.

---

## What It Does

Clinical systems produce HL7 v2 messages containing lab results (blood tests, cultures, etc.) and radiology reports. This application accepts those `.hl7` files through a web UI, processes them asynchronously through a serverless AWS pipeline, and stores the parsed, validated results in a database — with full idempotency so the same file can never be double-processed.

---

## System Design

```
  Browser (React)
       │
       │  PUT .hl7 file
       ▼
  ┌─────────────┐        s3:ObjectCreated        ┌─────────────────────┐
  │  S3 Bucket  │ ─────────────────────────────► │    SQS Queue        │
  │             │   (suffix filter: .hl7 only)    │  hl7-upload-events  │
  └─────────────┘                                 └────────┬────────────┘
                                                           │ BatchSize=1
                                                           ▼
                                                  ┌─────────────────────┐
                                                  │  Lambda Function    │
                                                  │   hl7-processor     │
                                                  │   (.NET 8)          │
                                                  └────────┬────────────┘
                                                           │
                                        ┌──────────────────┼──────────────────┐
                                        │                  │                  │
                                        ▼                  ▼                  ▼
                                  S3 GetObject       DynamoDB            S3 MoveObject
                                  (download)    (save result)         processed/ or errors/
                                                           │
                                                  ┌────────┴────────────┐
                                                  │  Dead Letter Queue  │
                                                  │  (after 3 retries)  │
                                                  └─────────────────────┘

  Browser (React)
       │
       │  Scan DynamoDB every 4s
       ▼
  ┌─────────────────────────────────────┐
  │  Processing Results Panel           │
  │  (live status: Persisted / Failed)  │
  └─────────────────────────────────────┘
```

---

## Processing Pipeline

Each uploaded file goes through these stages in sequence:

| Stage | Description |
|---|---|
| **Idempotency check** | Query DynamoDB GSI to detect if this exact file has already been processed. Duplicate → moved to `errors/` |
| **Download** | Fetch raw HL7 text from S3 |
| **Parse** | Extract MSH, PID, OBR, OBX segments into a structured domain model |
| **Validate** | Enforce rules: must be ORU^R01, must have patient ID, order info, and at least one observation |
| **Persist** | Write full parsed message to DynamoDB with status `Persisted` |
| **Move** | Copy file to `processed/` (success) or `errors/` (validation failure / duplicate) then delete from root |

If download or parse fails, the exception is re-thrown so SQS retries up to 3 times before routing to the Dead Letter Queue.

---

## AWS Infrastructure

All infrastructure is defined in `cloudformation/s3-bucket.yaml` and managed via CloudFormation stack `hl7-upload-stack`.

### S3 Bucket — `lab-and-radiology-hl7-files`

- Versioning enabled, public access fully blocked
- CORS configured to accept PUT/GET from any origin (browser uploads)
- S3 event notification fires on every `s3:ObjectCreated:*` for `.hl7` suffix → enqueues to SQS
- Bucket policy blocks subfolder uploads from the uploader IAM user (only root uploads allowed)
- Lambda is exempt from this policy so it can write to `processed/` and `errors/`

**Folder layout:**

```
lab-and-radiology-hl7-files/
├── <timestamp>-filename.hl7    ← uploaded here, processed within seconds
├── processed/                  ← successfully parsed & persisted files
└── errors/                     ← duplicates and validation failures
```

### SQS Queue — `hl7-upload-events`

- Receives S3 event notifications
- Visibility timeout: 180 s (≥ 6 × Lambda timeout)
- Redrive policy: 3 receive attempts before routing to DLQ
- Batch size 1 on the Lambda event source mapping — one message = one Lambda invocation

### SQS Dead Letter Queue — `hl7-upload-events-dlq`

- Receives messages after 3 failed Lambda attempts
- 14-day message retention for manual inspection and replay

### DynamoDB Table — `hl7-processed-messages`

- Billing: pay-per-request (on-demand)
- Primary key: `MessageId` (SHA-256 hex of `bucket/key`)
- Two Global Secondary Indexes:
  - `GSI-IdempotencyKey` — powers the duplicate check (query by `bucket/key`, filter for terminal statuses)
  - `GSI-Status-ProcessedAt` — supports filtering by status and time range

**Item attributes:** `MessageId`, `IdempotencyKey`, `CorrelationId`, `BucketName`, `ObjectKey`, `Status`, `CurrentStage`, `ErrorMessage`, `RetryCount`, `ProcessedAt`, `UploadedAt`, `MessageType`, parsed patient/order/observation data as JSON.

### Lambda Function — `hl7-processor`

- Runtime: .NET 8 (`dotnet8`)
- Handler: `LabRadProcessor.Lambda::LabRadProcessor.Lambda.Function::FunctionHandler`
- Memory: 512 MB, Timeout: 30 s
- Environment variables: `DYNAMODB_TABLE_NAME`, `LOG_LEVEL`, `ENVIRONMENT`
- Gracefully skips `s3:TestEvent` messages that AWS sends when the notification is first configured

### IAM

| Principal | Permissions |
|---|---|
| `HL7UploaderUser` | `s3:PutObject` on `*.hl7` root keys only; `dynamodb:Scan` + `dynamodb:Query` for the frontend |
| `HL7LambdaExecutionRole` | `s3:GetObject` + `s3:CopyObject` + `s3:PutObject` + `s3:DeleteObject`; DynamoDB CRUD; SQS consume; CloudWatch Logs |

---

## Code Structure

```
LabRadProccessor/
├── cloudformation/
│   └── s3-bucket.yaml              # Full AWS infrastructure definition
│
├── src/
│   ├── LabRadProcessor.Domain/     # Pure domain models — no AWS / framework dependencies
│   │   ├── Hl7Message.cs           # Root aggregate: all parsed data for one HL7 message
│   │   ├── Hl7Metadata.cs          # MSH segment fields (message type, sending app, etc.)
│   │   ├── PatientInfo.cs          # PID segment fields
│   │   ├── OrderInfo.cs            # OBR segment fields
│   │   ├── ObservationResult.cs    # OBX segment fields (one per observation)
│   │   ├── ProcessingStatus.cs     # Enum: Uploaded → Processing → Persisted / FailedValidation / etc.
│   │   └── ValidationResult.cs     # Holds list of validation error strings + IsValid flag
│   │
│   ├── LabRadProcessor.Application/  # Business logic — depends only on Domain + interfaces
│   │   ├── Interfaces/
│   │   │   ├── IFileStorageService.cs   # DownloadFileAsync, MoveFileAsync
│   │   │   ├── IHl7Parser.cs            # Parse(rawHl7) → Hl7Message
│   │   │   ├── IHl7Validator.cs         # Validate(message) → ValidationResult
│   │   │   └── IMessageRepository.cs    # SaveAsync, IsAlreadyProcessedAsync
│   │   ├── Models/
│   │   │   ├── S3FileReference.cs       # Bucket + Key extracted from SQS event
│   │   │   └── S3EventNotification.cs   # Deserialisation model for S3 → SQS JSON
│   │   └── Services/
│   │       ├── Hl7ProcessingService.cs  # Orchestrates the full pipeline (download → parse → validate → persist → move)
│   │       ├── Hl7Parser.cs             # Custom pipe-delimited HL7 v2 parser (no third-party library)
│   │       ├── Hl7Validator.cs          # ORU^R01 business rules
│   │       └── SqsMessageExtractor.cs   # Deserialises SQS message body into S3FileReference
│   │
│   ├── LabRadProcessor.Infrastructure/  # AWS SDK implementations of the interfaces
│   │   └── Aws/
│   │       ├── S3FileStorageService.cs         # GetObject (download), CopyObject + DeleteObject (move)
│   │       └── DynamoDbMessageRepository.cs    # PutItem (save), Query GSI (idempotency check)
│   │
│   └── LabRadProcessor.Lambda/      # AWS Lambda entry point + DI composition root
│       └── src/LabRadProcessor.Lambda/
│           └── Function.cs          # FunctionHandler: SQSEvent → SqsMessageExtractor → Hl7ProcessingService
│
├── tests/
│   └── LabRadProcessor.Tests/
│       ├── Parsing/                 # Unit tests for Hl7Parser (MSH, PID, OBR, OBX segments)
│       ├── Validation/              # Unit tests for Hl7Validator (required fields, message type)
│       ├── Application/             # Unit tests for Hl7ProcessingService (happy path, duplicate, failure)
│       ├── Mapping/                 # Unit tests for SqsMessageExtractor (valid events, test events)
│       └── Fixtures/                # Shared raw HL7 strings used across test classes
│
├── frontend/                        # Vite + React web UI
│   └── src/
│       ├── App.jsx                  # Root layout, wires upload → results refresh
│       └── components/
│           ├── HL7Uploader.jsx      # File picker, .hl7 validation, direct-to-S3 upload via AWS SDK
│           └── ProcessingResults.jsx # Polls DynamoDB Scan every 4 s, shows status badges per file
│
└── HL7/                             # Sample HL7 files for manual testing
    ├── lab1.hl7 … lab5.hl7          # Lab result messages
    └── rad1.hl7 … rad5.hl7          # Radiology result messages
```

---

## Domain Model

The `Hl7Message` aggregate holds all data extracted from one HL7 file:

```
Hl7Message
├── MessageId          SHA-256 of "bucket/key" — used as DynamoDB partition key
├── IdempotencyKey     "bucket/key" — used for duplicate detection via GSI
├── Status             Uploaded | Processing | Parsed | FailedValidation | Persisted | DuplicateIgnored
├── Hl7Metadata        MessageType (ORU), TriggerEvent (R01), SendingApplication, Version
├── PatientInfo        PatientId, Name, DateOfBirth, Gender
├── OrderInfo          OrderNumber, TestCode, TestName, OrderingProvider
└── ObservationResult[]  ObservationId, ValueType, Value, Units, ReferenceRange, AbnormalFlag
```

---

## Frontend

A single-page React app (Vite) that:

1. **Uploads** `.hl7` files directly to S3 using the AWS SDK for JavaScript (`@aws-sdk/client-s3`) with the `HL7UploaderUser` IAM credentials stored in `.env`. The key is prefixed with a Unix timestamp to avoid collisions.
2. **Displays results** by scanning the DynamoDB table directly (`@aws-sdk/client-dynamodb`) and showing each file's status, message type, and timestamp in a colour-coded badge panel. The panel polls every 4 seconds while any file is still in a non-terminal state.

### Environment variables (`.env`)

```
VITE_AWS_REGION=ap-south-1
VITE_AWS_ACCESS_KEY_ID=<HL7UploaderUser access key>
VITE_AWS_SECRET_ACCESS_KEY=<HL7UploaderUser secret key>
VITE_S3_BUCKET_NAME=lab-and-radiology-hl7-files
VITE_DYNAMODB_TABLE_NAME=hl7-processed-messages
```

---

## Deployment

### Prerequisites

- AWS CLI configured (`aws configure`)
- .NET 8 SDK
- `dotnet-lambda` global tool: `dotnet tool install -g Amazon.Lambda.Tools`
- Node.js 18+

### Deploy infrastructure + Lambda

```powershell
# Package Lambda
cd src/LabRadProcessor.Lambda/src/LabRadProcessor.Lambda
dotnet lambda package -o hl7-processor.zip

# Upload ZIP to the deployment bucket
aws s3 cp hl7-processor.zip s3://hl7-lambda-deployments-426061360429/

# Deploy / update CloudFormation stack
aws cloudformation update-stack `
  --stack-name hl7-upload-stack `
  --template-body file://cloudformation/s3-bucket.yaml `
  --capabilities CAPABILITY_NAMED_IAM `
  --region ap-south-1

aws cloudformation wait stack-update-complete --stack-name hl7-upload-stack --region ap-south-1

# Hot-update the Lambda code
aws lambda update-function-code `
  --function-name hl7-processor `
  --s3-bucket hl7-lambda-deployments-426061360429 `
  --s3-key hl7-processor.zip `
  --region ap-south-1
aws lambda wait function-updated --function-name hl7-processor --region ap-south-1
```

### Run the frontend

```powershell
cd frontend
npm install
npm run dev
# → http://localhost:5173
```

### Run tests

```powershell
dotnet test
```

---

## Error Handling & Reliability

| Scenario | Behaviour |
|---|---|
| Duplicate upload (same file uploaded twice) | Idempotency check detects terminal status in DynamoDB → file moved to `errors/`, SQS message deleted cleanly |
| HL7 validation failure (wrong type, missing segments) | Status set to `FailedValidation` in DynamoDB → file moved to `errors/` |
| S3 download failure | Exception re-thrown → SQS makes message visible again for retry |
| Lambda crash | SQS VisibilityTimeout expires → message retried up to 3 times → DLQ |
| AWS S3 test event | Detected by `"Event": "s3:TestEvent"` in the SQS body → silently skipped, not processed |
