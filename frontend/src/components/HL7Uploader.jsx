import { useRef, useState } from "react";
import { S3Client, PutObjectCommand } from "@aws-sdk/client-s3";

const s3 = new S3Client({
  region: import.meta.env.VITE_AWS_REGION,
  credentials: {
    accessKeyId: import.meta.env.VITE_AWS_ACCESS_KEY_ID,
    secretAccessKey: import.meta.env.VITE_AWS_SECRET_ACCESS_KEY,
  },
});

const BUCKET = import.meta.env.VITE_S3_BUCKET_NAME;

function hasAwsConfig() {
  return Boolean(
    import.meta.env.VITE_AWS_REGION &&
      import.meta.env.VITE_AWS_ACCESS_KEY_ID &&
      import.meta.env.VITE_AWS_SECRET_ACCESS_KEY &&
      BUCKET
  );
}

// Upload status values
const STATUS = {
  IDLE: "idle",
  UPLOADING: "uploading",
  SUCCESS: "success",
  ERROR: "error",
};

export default function HL7Uploader({ onUploadSuccess }) {
  const fileInputRef = useRef(null);
  const [selectedFile, setSelectedFile] = useState(null);
  const [validationError, setValidationError] = useState("");
  const [status, setStatus] = useState(STATUS.IDLE);
  const [uploadError, setUploadError] = useState("");

  function handleFileChange(e) {
    const file = e.target.files[0];
    setStatus(STATUS.IDLE);
    setUploadError("");

    if (!file) {
      setSelectedFile(null);
      setValidationError("");
      return;
    }

    const ext = file.name.split(".").pop().toLowerCase();
    if (ext !== "hl7") {
      setSelectedFile(null);
      setValidationError(`"${file.name}" is not an HL7 file. Only .hl7 files are accepted.`);
      // Reset the input so the same invalid file triggers onChange again if re-selected
      e.target.value = "";
      return;
    }

    setValidationError("");
    setSelectedFile(file);
  }

  async function handleUpload() {
    if (!selectedFile) return;

    if (!hasAwsConfig()) {
      setUploadError("Missing AWS configuration. Check the frontend .env file and restart the dev server.");
      setStatus(STATUS.ERROR);
      return;
    }

    setStatus(STATUS.UPLOADING);
    setUploadError("");

    const key = `${Date.now()}-${selectedFile.name}`;

    try {
      const fileBytes = new Uint8Array(await selectedFile.arrayBuffer());

      await s3.send(
        new PutObjectCommand({
          Bucket: BUCKET,
          Key: key,
          Body: fileBytes,
          ContentType: "application/hl7-v2",
        })
      );
      setStatus(STATUS.SUCCESS);
      setSelectedFile(null);
      if (fileInputRef.current) fileInputRef.current.value = "";
      if (onUploadSuccess) onUploadSuccess();
    } catch (err) {
      console.error("S3 upload error:", err);
      setUploadError(err.message || "Upload failed. Check your credentials and try again.");
      setStatus(STATUS.ERROR);
    }
  }

  return (
    <div className="bg-white rounded-2xl shadow-lg p-8 w-full max-w-lg">
      <h2 className="text-xl font-semibold text-gray-800 mb-1">Upload HL7 File</h2>
      <p className="text-sm text-gray-500 mb-6">
        Select a <span className="font-mono text-gray-700">.hl7</span> file to upload it to the
        processing pipeline.
      </p>

      {/* File Input */}
      <label className="block mb-4">
        <span className="sr-only">Choose HL7 file</span>
        <input
          ref={fileInputRef}
          type="file"
          accept=".hl7"
          onChange={handleFileChange}
          className="block w-full text-sm text-gray-600
            file:mr-4 file:py-2 file:px-4
            file:rounded-lg file:border-0
            file:text-sm file:font-medium
            file:bg-blue-50 file:text-blue-700
            hover:file:bg-blue-100
            cursor-pointer"
        />
      </label>

      {/* Validation error */}
      {validationError && (
        <div className="mb-4 flex items-start gap-2 rounded-lg bg-red-50 border border-red-200 px-4 py-3 text-sm text-red-700">
          <span className="mt-0.5 shrink-0">✕</span>
          <span>{validationError}</span>
        </div>
      )}

      {/* Selected file chip */}
      {selectedFile && status !== STATUS.SUCCESS && (
        <div className="mb-4 flex items-center gap-2 rounded-lg bg-gray-50 border border-gray-200 px-4 py-3 text-sm text-gray-700">
          <span>📄</span>
          <span className="truncate">{selectedFile.name}</span>
          <span className="ml-auto text-gray-400 shrink-0">
            {(selectedFile.size / 1024).toFixed(1)} KB
          </span>
        </div>
      )}

      {/* Upload button */}
      <button
        onClick={handleUpload}
        disabled={!selectedFile || status === STATUS.UPLOADING}
        className="w-full py-2.5 px-4 rounded-lg text-sm font-semibold text-white
          bg-blue-600 hover:bg-blue-700 active:bg-blue-800
          disabled:opacity-40 disabled:cursor-not-allowed
          transition-colors"
      >
        {status === STATUS.UPLOADING ? "Uploading…" : "Upload to S3"}
      </button>

      {/* Upload status */}
      {status === STATUS.SUCCESS && (
        <div className="mt-4 flex items-center gap-2 rounded-lg bg-green-50 border border-green-200 px-4 py-3 text-sm text-green-700">
          <span>✓</span>
          <span>File uploaded successfully.</span>
        </div>
      )}

      {status === STATUS.ERROR && uploadError && (
        <div className="mt-4 flex items-start gap-2 rounded-lg bg-red-50 border border-red-200 px-4 py-3 text-sm text-red-700">
          <span className="mt-0.5 shrink-0">✕</span>
          <span>{uploadError}</span>
        </div>
      )}
    </div>
  );
}
