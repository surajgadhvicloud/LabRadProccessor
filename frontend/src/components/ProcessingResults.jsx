import { useEffect, useState, useCallback } from "react";
import { DynamoDBClient, ScanCommand } from "@aws-sdk/client-dynamodb";
import { unmarshall } from "@aws-sdk/util-dynamodb";

const REGION = import.meta.env.VITE_AWS_REGION;
const TABLE = import.meta.env.VITE_DYNAMODB_TABLE_NAME || "hl7-processed-messages";

function makeDdbClient() {
  return new DynamoDBClient({
    region: REGION,
    credentials: {
      accessKeyId: import.meta.env.VITE_AWS_ACCESS_KEY_ID,
      secretAccessKey: import.meta.env.VITE_AWS_SECRET_ACCESS_KEY,
    },
  });
}

const STATUS_STYLE = {
  Persisted: "bg-green-100 text-green-800",
  Processing: "bg-yellow-100 text-yellow-800",
  DuplicateIgnored: "bg-gray-100 text-gray-600",
  FailedValidation: "bg-orange-100 text-orange-800",
  FailedProcessing: "bg-red-100 text-red-800",
  Parsed: "bg-blue-100 text-blue-800",
  Uploaded: "bg-blue-50 text-blue-600",
};

const STATUS_ICON = {
  Persisted: "✓",
  Processing: "⟳",
  DuplicateIgnored: "⊘",
  FailedValidation: "⚠",
  FailedProcessing: "✕",
  Parsed: "…",
  Uploaded: "↑",
};

function formatKey(idempotencyKey) {
  // "bucket/timestamp-filename.hl7" → "filename.hl7"
  const parts = idempotencyKey?.split("/") ?? [];
  const file = parts[parts.length - 1] ?? idempotencyKey;
  // strip leading timestamp prefix (digits + dash)
  return file.replace(/^\d+-/, "");
}

function formatTime(iso) {
  if (!iso) return "—";
  try {
    return new Date(iso).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit", second: "2-digit" });
  } catch {
    return iso;
  }
}

export default function ProcessingResults({ refreshTrigger }) {
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  const fetchResults = useCallback(async () => {
    if (!REGION || !import.meta.env.VITE_AWS_ACCESS_KEY_ID) return;
    setLoading(true);
    setError("");
    try {
      const client = makeDdbClient();
      const response = await client.send(
        new ScanCommand({
          TableName: TABLE,
          ProjectionExpression: "MessageId, IdempotencyKey, #s, ProcessedAt, MessageType",
          ExpressionAttributeNames: { "#s": "Status" },
          Limit: 20,
        })
      );
      const rows = (response.Items ?? [])
        .map((item) => unmarshall(item))
        .sort((a, b) => (b.ProcessedAt ?? "").localeCompare(a.ProcessedAt ?? ""));
      setItems(rows);
    } catch (err) {
      setError(err.message || "Failed to load results.");
    } finally {
      setLoading(false);
    }
  }, []);

  // Fetch on mount and whenever a new upload triggers a refresh
  useEffect(() => {
    fetchResults();
  }, [fetchResults, refreshTrigger]);

  // Auto-refresh every 4 seconds while any item is still in a non-terminal state
  useEffect(() => {
    const hasInProgress = items.some(
      (i) => i.Status === "Uploaded" || i.Status === "Processing" || i.Status === "Parsed"
    );
    if (!hasInProgress) return;
    const id = setInterval(fetchResults, 4000);
    return () => clearInterval(id);
  }, [items, fetchResults]);

  if (!REGION || !import.meta.env.VITE_AWS_ACCESS_KEY_ID) return null;

  return (
    <div className="bg-white rounded-2xl shadow-lg p-6 w-full max-w-lg mt-6">
      <div className="flex items-center justify-between mb-4">
        <h2 className="text-base font-semibold text-gray-800">Processing Results</h2>
        <button
          onClick={fetchResults}
          disabled={loading}
          className="text-xs text-blue-600 hover:text-blue-800 disabled:opacity-40"
        >
          {loading ? "Refreshing…" : "↻ Refresh"}
        </button>
      </div>

      {error && (
        <div className="mb-3 rounded-lg bg-red-50 border border-red-200 px-3 py-2 text-xs text-red-700">
          {error}
        </div>
      )}

      {!loading && items.length === 0 && !error && (
        <p className="text-sm text-gray-400 text-center py-4">No processed files yet.</p>
      )}

      {items.length > 0 && (
        <ul className="space-y-2">
          {items.map((item) => (
            <li
              key={item.MessageId}
              className="flex items-center gap-3 rounded-lg border border-gray-100 bg-gray-50 px-4 py-3"
            >
              <span
                className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium shrink-0 ${
                  STATUS_STYLE[item.Status] ?? "bg-gray-100 text-gray-600"
                }`}
              >
                <span>{STATUS_ICON[item.Status] ?? "?"}</span>
                {item.Status}
              </span>
              <span className="text-sm text-gray-700 truncate flex-1">
                {formatKey(item.IdempotencyKey)}
              </span>
              {item.MessageType && (
                <span className="text-xs text-gray-400 shrink-0 font-mono">{item.MessageType}</span>
              )}
              <span className="text-xs text-gray-400 shrink-0">{formatTime(item.ProcessedAt)}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
