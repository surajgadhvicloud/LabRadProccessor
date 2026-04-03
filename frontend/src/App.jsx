import { useState } from "react";
import HL7Uploader from "./components/HL7Uploader";
import ProcessingResults from "./components/ProcessingResults";

export default function App() {
  const [refreshTrigger, setRefreshTrigger] = useState(0);

  return (
    <div className="min-h-screen bg-gradient-to-br from-blue-50 to-indigo-100 flex flex-col items-center justify-center px-4 py-12">
      <header className="mb-8 text-center">
        <h1 className="text-3xl font-bold text-gray-900 tracking-tight">
          Lab &amp; Radiology HL7 Processor
        </h1>
        <p className="mt-2 text-gray-500 text-sm">
          Step 1 — Upload HL7 files to the processing pipeline
        </p>
      </header>
      <HL7Uploader onUploadSuccess={() => setRefreshTrigger((n) => n + 1)} />
      <ProcessingResults refreshTrigger={refreshTrigger} />
    </div>
  );
}
