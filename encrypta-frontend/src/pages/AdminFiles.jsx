import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

const PAGE_SIZE = 10;
const STATUS_FILTERS = {
  all: "All",
  encrypted: "Encrypted",
  notEncrypted: "NotEncrypted",
  active: "Active",
  archived: "Archived",
};
const SHARING_FILTERS = {
  all: "All",
  shared: "Shared",
  notShared: "NotShared",
};
const SORT_OPTIONS = {
  newest: "Newest",
  oldest: "Oldest",
  nameAz: "NameAZ",
  nameZa: "NameZA",
  ownerAz: "OwnerAZ",
};

function AdminFiles() {
  const [files, setFiles] = useState([]);
  const [searchInput, setSearchInput] = useState("");
  const [searchTerm, setSearchTerm] = useState("");
  const [statusFilter, setStatusFilter] = useState(STATUS_FILTERS.all);
  const [sharingFilter, setSharingFilter] = useState(SHARING_FILTERS.all);
  const [sortBy, setSortBy] = useState(SORT_OPTIONS.newest);
  const [pageNumber, setPageNumber] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const isMountedRef = useRef(true);
  const latestLoadRequestId = useRef(0);

  const queryParams = useMemo(
    () => ({
      pageNumber,
      pageSize: PAGE_SIZE,
      searchTerm,
      statusFilter,
      sharingFilter,
      sortBy,
    }),
    [pageNumber, searchTerm, statusFilter, sharingFilter, sortBy]
  );

  const loadFiles = useCallback(async () => {
    const requestId = latestLoadRequestId.current + 1;
    latestLoadRequestId.current = requestId;
    if (isMountedRef.current) {
      setLoading(true);
    }

    try {
      const response = await api.get("/files/admin-overview", {
        params: queryParams,
        headers: getAuthHeaders(),
      });

      if (!isMountedRef.current || requestId !== latestLoadRequestId.current) {
        return;
      }

      setFiles(response.data.files || []);
      setTotalPages(Math.max(1, response.data.totalPages || 1));
    } catch (error) {
      console.error(error);
      if (isMountedRef.current && requestId === latestLoadRequestId.current) {
        Swal.fire("File Oversight Error", "Unable to load organizational files.", "error");
      }
    } finally {
      if (isMountedRef.current && requestId === latestLoadRequestId.current) {
        setLoading(false);
      }
    }
  }, [queryParams]);

  useEffect(() => {
    isMountedRef.current = true;

    return () => {
      isMountedRef.current = false;
      latestLoadRequestId.current += 1;
    };
  }, []);

  useEffect(() => {
    loadFiles();
  }, [loadFiles]);

  useEffect(() => {
    const timeoutId = window.setTimeout(() => {
      setSearchTerm(searchInput);
      setPageNumber(1);
    }, 350);

    return () => window.clearTimeout(timeoutId);
  }, [searchInput]);

  const updateSearch = (value) => {
    setSearchInput(value);
  };

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">File Oversight</h2>
            <p className="page-subtitle">View organizational file ownership and sharing activity.</p>
          </div>
          <button className="btn btn-outline-primary align-self-md-start" onClick={loadFiles}>
            <i className="bi bi-arrow-repeat" aria-hidden="true"></i>
            Refresh
          </button>
        </div>

        <div className="row g-2 toolbar">
          <div className="col-12 col-xl-5">
            <input
              className="form-control"
              placeholder="Search file, owner, username, or department..."
              value={searchInput}
              onChange={(event) => updateSearch(event.target.value)}
            />
          </div>
          <div className="col-12 col-sm-6 col-xl-2">
            <select
              className="form-select"
              value={statusFilter}
              onChange={(event) => {
                setStatusFilter(event.target.value);
                setPageNumber(1);
              }}
            >
              <option value={STATUS_FILTERS.all}>All Statuses</option>
              <option value={STATUS_FILTERS.encrypted}>Encrypted</option>
              <option value={STATUS_FILTERS.notEncrypted}>Not Encrypted</option>
              <option value={STATUS_FILTERS.active}>Active</option>
              <option value={STATUS_FILTERS.archived}>Archived</option>
            </select>
          </div>
          <div className="col-12 col-sm-6 col-xl-2">
            <select
              className="form-select"
              value={sharingFilter}
              onChange={(event) => {
                setSharingFilter(event.target.value);
                setPageNumber(1);
              }}
            >
              <option value={SHARING_FILTERS.all}>All Sharing</option>
              <option value={SHARING_FILTERS.shared}>Shared</option>
              <option value={SHARING_FILTERS.notShared}>Not Shared</option>
            </select>
          </div>
          <div className="col-12 col-xl-3">
            <select
              className="form-select"
              value={sortBy}
              onChange={(event) => {
                setSortBy(event.target.value);
                setPageNumber(1);
              }}
            >
              <option value={SORT_OPTIONS.newest}>Newest Uploads</option>
              <option value={SORT_OPTIONS.oldest}>Oldest Uploads</option>
              <option value={SORT_OPTIONS.nameAz}>File Name (A-Z)</option>
              <option value={SORT_OPTIONS.nameZa}>File Name (Z-A)</option>
              <option value={SORT_OPTIONS.ownerAz}>Owner (A-Z)</option>
            </select>
          </div>
        </div>

        <div className="card">
          <div className="table-responsive">
            <table className="table table-striped table-hover align-middle mb-0">
              <thead className="table-light">
                <tr>
                  <th>File</th>
                  <th>Owner</th>
                  <th>Status</th>
                  <th>Uploaded</th>
                  <th>Sharing Activity</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td colSpan="5" className="text-center py-4">
                      <span className="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                      Loading files...
                    </td>
                  </tr>
                ) : files.length ? (
                  files.map((file) => (
                    <tr key={file.id}>
                      <td>
                        <div className="fw-semibold">{file.fileName}</div>
                        <div className="text-muted small">{formatSize(file.fileSize)}</div>
                      </td>
                      <td>
                        <div>{file.owner}</div>
                        <div className="text-muted small">{file.ownerDepartment}</div>
                        <div className="text-muted small">{file.ownerEmail}</div>
                      </td>
                      <td>
                        <div className="d-flex flex-column gap-1">
                          <span className={`status-text ${file.isEncrypted ? "status-success" : "status-muted"}`}>
                            {file.isEncrypted ? "Encrypted" : "Not Encrypted"}
                          </span>
                          {file.isArchived && <span className="status-text status-warning">Archived</span>}
                          {file.integrityFailureCount > 0 && (
                            <span className="status-text status-danger">Integrity Alert</span>
                          )}
                        </div>
                      </td>
                      <td>{new Date(file.uploadedAt).toLocaleString()}</td>
                      <td>
                        {file.shares?.length ? (
                          <div className="d-flex flex-column gap-2">
                            {file.shares.map((share) => (
                              <div key={share.id} className="border rounded p-2">
                                <div>
                                  <strong>{share.sender}</strong> sent to <strong>{share.recipient}</strong>
                                </div>
                                <div className="text-muted small">
                                  {share.senderDepartment} to {share.recipientDepartment}
                                </div>
                                <div className="d-flex flex-wrap gap-1 mt-1">
                                  <span className="text-muted fw-semibold">{share.permission}</span>
                                  {share.isRevoked && <span className="status-text status-muted">Revoked</span>}
                                  {share.isExpired && <span className="status-text status-warning">Expired</span>}
                                  <span className="text-muted">
                                    Downloads {share.downloadCount}
                                    {share.maxDownloads ? `/${share.maxDownloads}` : ""}
                                  </span>
                                </div>
                                <div className="text-muted small mt-1">
                                  Shared {new Date(share.sharedDate).toLocaleString()}
                                  {share.expirationDate
                                    ? `, expires ${new Date(share.expirationDate).toLocaleDateString()}`
                                    : ""}
                                </div>
                              </div>
                            ))}
                          </div>
                        ) : (
                          <span className="text-muted">Not shared</span>
                        )}
                      </td>
                    </tr>
                  ))
                ) : (
                  <tr>
                    <td colSpan="5" className="text-center py-4">
                      <div className="empty-state">
                        <span className="empty-state-icon">
                          <i className="bi bi-folder-check" aria-hidden="true"></i>
                        </span>
                        <p className="empty-state-title">No files found</p>
                        <p className="empty-state-text">Try a different search or filter combination.</p>
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>

        <div className="d-flex justify-content-between align-items-center mt-3">
          <button
            className="btn btn-secondary"
            disabled={pageNumber === 1}
            onClick={() => setPageNumber(pageNumber - 1)}
          >
            <i className="bi bi-chevron-left" aria-hidden="true"></i>
            Previous
          </button>

          <span>
            Page {pageNumber} of {totalPages}
          </span>

          <button
            className="btn btn-secondary"
            disabled={pageNumber === totalPages}
            onClick={() => setPageNumber(pageNumber + 1)}
          >
            <i className="bi bi-chevron-right" aria-hidden="true"></i>
            Next
          </button>
        </div>
      </div>
    </>
  );
}

function formatSize(bytes = 0) {
  if (!bytes) {
    return "0 KB";
  }

  const units = ["B", "KB", "MB", "GB"];
  const unitIndex = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
  const size = bytes / 1024 ** unitIndex;

  return `${size.toFixed(size >= 10 || unitIndex === 0 ? 0 : 1)} ${units[unitIndex]}`;
}

export default AdminFiles;
