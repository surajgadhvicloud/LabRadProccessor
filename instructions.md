# HL7 Lab and Radiology Processor Instructions

## Overview
Pipeline flow: React app -> S3 -> SQS -> Lambda -> DynamoDB

Current implementation status:
- S3 bucket upload is implemented
- React HL7 upload app is implemented
- S3 event notification to SQS is implemented

## CloudFormation commands
Use these from the project root.

Validate template:
aws cloudformation validate-template --template-body file://cloudformation/s3-bucket.yaml

Create stack (first time) — requires Lambda ZIP already uploaded to S3:
aws cloudformation create-stack --stack-name hl7-upload-stack --template-body file://cloudformation/s3-bucket.yaml --capabilities CAPABILITY_NAMED_IAM --parameters ParameterKey=LambdaS3Bucket,ParameterValue=<your-deployment-bucket> ParameterKey=LambdaS3Key,ParameterValue=hl7-processor.zip

Wait for create:
aws cloudformation wait stack-create-complete --stack-name hl7-upload-stack

Update stack (if stack already exists):
aws cloudformation update-stack --stack-name hl7-upload-stack --template-body file://cloudformation/s3-bucket.yaml --capabilities CAPABILITY_NAMED_IAM --parameters ParameterKey=LambdaS3Bucket,ParameterValue=<your-deployment-bucket> ParameterKey=LambdaS3Key,ParameterValue=hl7-processor.zip

Wait for update:
aws cloudformation wait stack-update-complete --stack-name hl7-upload-stack

Show outputs:
aws cloudformation describe-stacks --stack-name hl7-upload-stack --query "Stacks[0].Outputs[*].[OutputKey,OutputValue]" --output table

## Deploy Lambda
Build and package the Lambda ZIP:
cd src/LabRadProcessor.Lambda/src/LabRadProcessor.Lambda
dotnet lambda package --output-package hl7-processor.zip

Upload ZIP to your deployment S3 bucket:
aws s3 cp hl7-processor.zip s3://<your-deployment-bucket>/hl7-processor.zip

Then run update-stack above (or create-stack on first deploy).
aws cloudformation create-stack --stack-name hl7-upload-stack --template-body file://cloudformation/s3-bucket.yaml --capabilities CAPABILITY_NAMED_IAM --parameters ParameterKey=LambdaS3Bucket,ParameterValue=<your-deployment-bucket> ParameterKey=LambdaS3Key,ParameterValue=hl7-processor.zip

Wait for create:
aws cloudformation wait stack-create-complete --stack-name hl7-upload-stack

Update stack (if stack already exists):
aws cloudformation update-stack --stack-name hl7-upload-stack --template-body file://cloudformation/s3-bucket.yaml --capabilities CAPABILITY_NAMED_IAM --parameters ParameterKey=LambdaS3Bucket,ParameterValue=<your-deployment-bucket> ParameterKey=LambdaS3Key,ParameterValue=hl7-processor.zip

Wait for update:
aws cloudformation wait stack-update-complete --stack-name hl7-upload-stack

Show outputs:
aws cloudformation describe-stacks --stack-name hl7-upload-stack --query "Stacks[0].Outputs[*].[OutputKey,OutputValue]" --output table

## Deploy Lambda
Build and package the Lambda ZIP:
cd src/LabRadProcessor.Lambda/src/LabRadProcessor.Lambda
dotnet lambda package --output-package hl7-processor.zip

Upload ZIP to your deployment S3 bucket:
aws s3 cp hl7-processor.zip s3://<your-deployment-bucket>/hl7-processor.zip

Then run update-stack above (or create-stack on first deploy).

## Frontend setup
Set these in frontend/.env:
- VITE_AWS_REGION
- VITE_AWS_ACCESS_KEY_ID
- VITE_AWS_SECRET_ACCESS_KEY
- VITE_S3_BUCKET_NAME

Run app:
cd frontend
npm install
npm run dev

## Verify SQS event message
After uploading a .hl7 file, read one message:
aws sqs receive-message --queue-url <QueueUrl-from-stack-output> --max-number-of-messages 1

Expected message fields:
- Records[0].s3.bucket.name
- Records[0].s3.object.key
- Records[0].eventName
- Records[0].eventTime

## Lambda processor (.NET 8)

Solution file: `LabRadProcessor.slnx`

Build:
cd C:\Code\MVP\LabRadProccessor
dotnet build LabRadProcessor.slnx

Run tests:
dotnet test tests/LabRadProcessor.Tests/LabRadProcessor.Tests.csproj

Project layout:
- src/LabRadProcessor.Domain          → Domain models (Hl7Message, PatientInfo, etc.)
- src/LabRadProcessor.Application     → Interfaces + Services (Hl7Parser, Hl7Validator, Hl7ProcessingService, SqsMessageExtractor)
- src/LabRadProcessor.Infrastructure  → AWS adapters (S3FileStorageService, DynamoDbMessageRepository)
- src/LabRadProcessor.Lambda          → Lambda entry point (Function.cs, Startup.cs)
- tests/LabRadProcessor.Tests         → xUnit unit tests (32 tests, all passing)

Required Lambda environment variables:
- DYNAMODB_TABLE_NAME   → hl7-processed-messages
- LOG_LEVEL             → Information (default)

Lambda handler:
LabRadProcessor.Lambda::LabRadProcessor.Lambda.Function::FunctionHandler

DynamoDB table:
- Name: hl7-processed-messages
- PK: MessageId (SHA-256 hex of bucket/key)
- GSI: GSI-IdempotencyKey on IdempotencyKey (used for idempotency check)
- GSI: GSI-Status-ProcessedAt on Status + ProcessedAt (for queries)

IAM permissions needed for Lambda execution role:
- s3:GetObject on lab-and-radiology-hl7-files/*
- dynamodb:PutItem, GetItem, UpdateItem, Query on hl7-processed-messages
- sqs:ReceiveMessage, DeleteMessage, GetQueueAttributes on hl7-upload-events
- logs:CreateLogGroup, CreateLogStream, PutLogEvents

DLQ (add to CloudFormation):
- hl7-upload-events-dlq (14-day retention)
- Redrive policy: maxReceiveCount=3

## Troubleshooting
- Stack already exists: use update-stack instead of create-stack.
- No updates are to be performed: stack is already in sync.
- Missing AWS config in app: update frontend/.env and restart dev server.
- No SQS message: check bucket name, queue URL, and region.
