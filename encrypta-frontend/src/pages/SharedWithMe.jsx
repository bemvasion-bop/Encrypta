import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders, getCurrentUser } from "../services/api";
import Swal from "sweetalert2";

const DEFAULT_PAGE_NUMBER = 1;
const PAGE_SIZE = 10;

const SORT_OPTIONS = {
  newest: "Newest",
  oldest: "Oldest",
  nameAz: "NameAZ",
  nameZa: "NameZA",
};

const emptyPreview = {
  fileName: "",
  url: "",
  contentType: "",
  message: "",
  isLoading: false,
};

const getErrorMessage = (error, fallbackMessage) => {
  const responseMessage = error.response?.data;

  if (typeof responseMessage === "string") {
    return responseMessage;
  }

  return responseMessage?.message || responseMessage?.Message || fallbackMessage;
};

const getBlobErrorMessage = async (error, fallbackMessage) => {
  const responseMessage = error.response?.data;

  if (responseMessage instanceof Blob) {
    return (await responseMessage.text()) || fallbackMessage;
  }

  if (typeof responseMessage === "string") {
    return responseMessage;
  }

  return responseMessage?.message || responseMessage?.Message || fallbackMessage;
};

const getPermissionBadgeClass = (permission) => {
  if (permission === "Editor") {
    return "bg-success";
  }

  if (permission === "Downloader") {
    return "bg-primary";
  }

  return "bg-secondary";
};

function SharedWithMe() {
  const role = getCurrentUser()?.role || "";
  const [shares, setShares] = useState([]);
  const [searchTerm, setSearchTerm] = useState("");
  const [sortBy, setSortBy] = useState(SORT_OPTIONS.newest);
  const [pageNumber, setPageNumber] = useState(DEFAULT_PAGE_NUMBER);
  const [paginationMeta, setPaginationMeta] = useState({
    totalShares: 0,
    totalPages: 1,
  });
  const [preview, setPreview] = useState(emptyPreview);

  const latestLoadRequestId = useRef(0);

  const queryParams = useMemo(
    () => ({
      pageNumber,
      pageSize: PAGE_SIZE,
      searchTerm,
      sortBy,
    }),
    [pageNumber, searchTerm, sortBy]
  );

  const loadShares = useCallback(async () => {
    const requestId = latestLoadRequestId.current + 1;
    latestLoadRequestId.current = requestId;

    try {
      const response = await api.get("/files/shared-with-me", {
        params: queryParams,
        headers: getAuthHeaders(),
      });

      if (requestId !== latestLoadRequestId.current) {
        return response.data;
      }

      setShares(response.data.shares || []);
      setPaginationMeta({
        totalShares: response.data.totalShares || 0,
        totalPages: Math.max(1, response.data.totalPages || 1),
      });

      return response.data;
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Shared Files Error",
        text: "Failed to load files shared with you.",
        confirmButtonColor: "#dc3545",
      });
      throw error;
    }
  }, [queryParams]);

  useEffect(() => {
    loadShares().catch(() => {});
  }, [loadShares]);

  useEffect(() => {
    return () => {
      if (preview.url) {
        window.URL.revokeObjectURL(preview.url);
      }
    };
  }, [preview.url]);

  const refreshAfterMutation = useCallback(async () => {
    await loadShares();
  }, [loadShares]);

  const downloadFile = useCallback(async (share) => {
    try {
      const response = await api.get(`/files/download/${share.fileId}`, {
        responseType: "blob",
        headers: getAuthHeaders(),
      });

      const url = window.URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement("a");

      link.href = url;
      link.download = share.fileName;
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Download Failed",
        text: getErrorMessage(error, "Unable to download the selected file."),
        confirmButtonColor: "#dc3545",
      });
    }
  }, []);

  const viewFile = useCallback(async (share) => {
    if (!share) {
      return;
    }

    setPreview((currentPreview) => {
      if (currentPreview.url) {
        window.URL.revokeObjectURL(currentPreview.url);
      }

      return {
        ...emptyPreview,
        fileName: share.fileName,
        isLoading: true,
      };
    });

    try {
      const response = await api.get(`/files/view/${share.fileId}`, {
        responseType: "blob",
        headers: getAuthHeaders(),
      });

      const contentType = response.headers["content-type"] || "";
      const url = window.URL.createObjectURL(
        new Blob([response.data], { type: contentType })
      );

      setPreview({
        fileName: share.fileName,
        url,
        contentType,
        message: "",
        isLoading: false,
      });
    } catch (error) {
      console.error(error);
      setPreview({
        fileName: share.fileName,
        url: "",
        contentType: "",
        message: await getBlobErrorMessage(
          error,
          "Preview is not available for this file type. Please download the file."
        ),
        isLoading: false,
      });
    }
  }, []);

  const encryptFile = useCallback(
    async (share) => {
      try {
        await api.post(
          `/files/encrypt/${share.fileId}`,
          {},
          {
            headers: getAuthHeaders(),
          }
        );

        Swal.fire({
          icon: "success",
          title: "File Encrypted",
          text: "The shared file has been encrypted successfully.",
          timer: 1500,
          showConfirmButton: false,
        });
        await refreshAfterMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Encryption Failed",
          text: getErrorMessage(error, "Failed to encrypt the shared file."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterMutation]
  );

  const decryptFile = useCallback(
    async (share) => {
      try {
        await api.post(
          `/files/decrypt/${share.fileId}`,
          {},
          {
            headers: getAuthHeaders(),
          }
        );

        Swal.fire({
          icon: "success",
          title: "File Decrypted",
          text: "The shared file has been decrypted successfully.",
          timer: 1500,
          showConfirmButton: false,
        });
        await refreshAfterMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Decryption Failed",
          text: getErrorMessage(error, "Failed to decrypt the shared file."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterMutation]
  );

  const handleSearchChange = useCallback((event) => {
    setSearchTerm(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const handleSortChange = useCallback((event) => {
    setSortBy(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const goToPreviousPage = useCallback(() => {
    setPageNumber((currentPageNumber) =>
      Math.max(DEFAULT_PAGE_NUMBER, currentPageNumber - 1)
    );
  }, []);

  const goToNextPage = useCallback(() => {
    setPageNumber((currentPageNumber) =>
      Math.min(paginationMeta.totalPages, currentPageNumber + 1)
    );
  }, [paginationMeta.totalPages]);

  const goToPage = useCallback((nextPageNumber) => {
    setPageNumber(nextPageNumber);
  }, []);

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Shared With Me</h2>
            <p className="page-subtitle">Files other users have shared with your account.</p>
          </div>
        </div>

        <div className="row g-2 toolbar">
          <div className="col-12 col-lg-8">
            <input
              type="text"
              className="form-control"
              placeholder="Search owner, filename, or department..."
              value={searchTerm}
              onChange={handleSearchChange}
            />
          </div>

          <div className="col-12 col-lg-4">
            <select
              className="form-select"
              value={sortBy}
              onChange={handleSortChange}
            >
              <option value={SORT_OPTIONS.newest}>Newest</option>
              <option value={SORT_OPTIONS.oldest}>Oldest</option>
              <option value={SORT_OPTIONS.nameAz}>Name (A-Z)</option>
              <option value={SORT_OPTIONS.nameZa}>Name (Z-A)</option>
            </select>
          </div>
        </div>

        <div className="card">
          <div className="card-body p-0">
            <div className="table-responsive">
              <table className="table table-striped table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th>File Name</th>
                    <th>Owner</th>
                    <th>Department</th>
                    <th>Permission</th>
                    <th>Status</th>
                    <th>Shared Date</th>
                    <th className="sharing-actions-column">Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {shares.length > 0 ? (
                    shares.map((share) => {
                      const canView = !share.isExpired && !share.isArchived;
                      const canDownload =
                        !share.isExpired &&
                        (share.permission === "Downloader" || share.permission === "Editor");
                      const canEdit =
                        role === "Employee" &&
                        !share.isExpired &&
                        share.permission === "Editor";

                      return (
                        <tr key={share.id}>
                          <td>{share.fileName}</td>
                          <td>{share.owner}</td>
                          <td>{share.department}</td>
                          <td>
                            <span className={`badge ${getPermissionBadgeClass(share.permission)}`}>
                              {share.permission}
                            </span>
                          </td>
                          <td>
                            {share.isExpired ? (
                              <span className="status-text status-danger">Expired</span>
                            ) : share.isArchived ? (
                              <span className="status-text status-warning">Archived</span>
                            ) : (
                              <span className="status-text status-success">Active</span>
                            )}
                          </td>
                          <td>{new Date(share.sharedDate).toLocaleString()}</td>
                          <td>
                            <div className="table-actions">
                              {canView && (
                                <button
                                  className="btn btn-outline-secondary btn-sm text-nowrap sharing-action-button"
                                  data-bs-toggle="modal"
                                  data-bs-target="#previewModal"
                                  onClick={() => viewFile(share)}
                                >
                                  <i className="bi bi-eye" aria-hidden="true"></i>
                                  View
                                </button>
                              )}

                              {canDownload && (
                                <button
                                  className="btn btn-primary btn-sm text-nowrap sharing-action-button"
                                  onClick={() => downloadFile(share)}
                                >
                                  <i className="bi bi-download" aria-hidden="true"></i>
                                  Download
                                </button>
                              )}

                              {canEdit && (
                                share.isEncrypted ? (
                                  <button
                                    className="btn btn-success btn-sm text-nowrap sharing-action-button"
                                    onClick={() => decryptFile(share)}
                                  >
                                    <i className="bi bi-unlock" aria-hidden="true"></i>
                                    Decrypt
                                  </button>
                                ) : (
                                  <button
                                    className="btn btn-warning btn-sm text-nowrap sharing-action-button"
                                    onClick={() => encryptFile(share)}
                                  >
                                    <i className="bi bi-lock" aria-hidden="true"></i>
                                    Encrypt
                                  </button>
                                )
                              )}

                              {!canDownload && !canEdit && (
                                <span className="text-muted">View only</span>
                              )}
                            </div>
                          </td>
                        </tr>
                      );
                    })
                  ) : (
                    <tr>
                      <td colSpan="7" className="text-center py-4">
                        <div className="empty-state">
                          <span className="empty-state-icon">
                            <i className="bi bi-inbox" aria-hidden="true"></i>
                          </span>
                          <p className="empty-state-title">No shared files</p>
                          <p className="empty-state-text">Files shared with you will appear in this list.</p>
                        </div>
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        <nav className="mt-3" aria-label="Shared files pagination">
          <ul className="pagination justify-content-center">
            <li className={`page-item ${pageNumber === 1 ? "disabled" : ""}`}>
              <button className="page-link" onClick={goToPreviousPage}>
                Previous
              </button>
            </li>

            {Array.from({ length: paginationMeta.totalPages }, (_, index) => {
              const paginationPageNumber = index + 1;

              return (
                <li
                  key={paginationPageNumber}
                  className={`page-item ${
                    pageNumber === paginationPageNumber ? "active" : ""
                  }`}
                >
                  <button
                    className="page-link"
                    onClick={() => goToPage(paginationPageNumber)}
                  >
                    {paginationPageNumber}
                  </button>
                </li>
              );
            })}

            <li
              className={`page-item ${
                pageNumber === paginationMeta.totalPages ? "disabled" : ""
              }`}
            >
              <button className="page-link" onClick={goToNextPage}>
                Next
              </button>
            </li>
          </ul>
        </nav>
      </div>

      <div
        className="modal fade"
        id="previewModal"
        tabIndex="-1"
        aria-hidden="true"
      >
        <div className="modal-dialog modal-xl modal-dialog-centered">
          <div className="modal-content">
            <div className="modal-header">
              <h5 className="modal-title">{preview.fileName || "File Preview"}</h5>
              <button
                type="button"
                className="btn-close"
                data-bs-dismiss="modal"
                aria-label="Close preview modal"
              ></button>
            </div>

            <div className="modal-body">
              {preview.isLoading ? (
                <div className="text-center text-muted py-5">
                  <span className="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                  Loading preview...
                </div>
              ) : preview.message ? (
                <div className="alert alert-info mb-0">{preview.message}</div>
              ) : preview.url && preview.contentType.startsWith("image/") ? (
                <img
                  className="img-fluid d-block mx-auto file-preview-image"
                  src={preview.url}
                  alt={preview.fileName}
                />
              ) : preview.url ? (
                <iframe
                  className="file-preview-frame"
                  src={preview.url}
                  title={preview.fileName}
                ></iframe>
              ) : (
                <div className="text-center text-muted py-5">
                  No preview available.
                </div>
              )}
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

export default SharedWithMe;
