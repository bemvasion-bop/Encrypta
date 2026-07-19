import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getCurrentUser } from "../services/api";
import Swal from "sweetalert2";

const DEFAULT_PAGE_NUMBER = 1;
const PAGE_SIZE = 10;

const STATUS_FILTERS = {
  all: "All",
  encrypted: "Encrypted",
  notEncrypted: "NotEncrypted",
};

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

const getAuthHeaders = () => ({
  Authorization: `Bearer ${localStorage.getItem("token")}`,
});

const getErrorMessage = (error, fallbackMessage) => {
  const responseMessage = error.response?.data;

  if (typeof responseMessage === "string") {
    return responseMessage;
  }

  return responseMessage?.message || responseMessage?.Message || fallbackMessage;
};

const normalizeUploadedFile = (file) => {
  if (!file) {
    return null;
  }

  return {
    id: file.id ?? file.Id,
    fileName: file.fileName ?? file.FileName,
    fileSize: file.fileSize ?? file.FileSize,
    uploadedAt: file.uploadedAt ?? file.UploadedAt,
    isEncrypted: file.isEncrypted ?? file.IsEncrypted,
  };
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

function Files() {
  const role = getCurrentUser()?.role || "";
  const canModifyFiles = role === "Employee";
  const [files, setFiles] = useState([]);
  const [searchTerm, setSearchTerm] = useState("");
  const [selectedFile, setSelectedFile] = useState(null);
  const [fileToShare, setFileToShare] = useState(null);
  const [shareRecipients, setShareRecipients] = useState([]);
  const [recipientSearch, setRecipientSearch] = useState("");
  const [isRecipientDropdownOpen, setIsRecipientDropdownOpen] = useState(false);
  const [shareForm, setShareForm] = useState({
    sharedWithUserId: "",
    permission: "Viewer",
    expirationDate: "",
    maxDownloads: "",
    watermark: false,
  });
  const [isUploading, setIsUploading] = useState(false);
  const [isArchiving, setIsArchiving] = useState(false);
  const [isSharing, setIsSharing] = useState(false);
  const [preview, setPreview] = useState(emptyPreview);
  const [pageNumber, setPageNumber] = useState(DEFAULT_PAGE_NUMBER);
  const [paginationMeta, setPaginationMeta] = useState({
    totalFiles: 0,
    totalPages: 1,
  });
  const [statusFilter, setStatusFilter] = useState(STATUS_FILTERS.all);
  const [sortBy, setSortBy] = useState(SORT_OPTIONS.newest);

  const fileInputRef = useRef(null);
  const closeUploadModalButtonRef = useRef(null);
  const closeShareModalButtonRef = useRef(null);
  const latestLoadRequestId = useRef(0);

  const fileQueryParams = useMemo(
    () => ({
      pageNumber,
      pageSize: PAGE_SIZE,
      searchTerm,
      statusFilter,
      sortBy,
    }),
    [pageNumber, searchTerm, statusFilter, sortBy]
  );

  const filteredShareRecipients = useMemo(() => {
    const normalizedSearch = recipientSearch.trim().toLowerCase();

    if (!normalizedSearch) {
      return shareRecipients;
    }

    return shareRecipients.filter((recipient) =>
      [
        recipient.fullName,
        recipient.email,
        recipient.departmentName,
        recipient.roleName,
      ]
        .filter(Boolean)
        .some((value) => value.toLowerCase().includes(normalizedSearch))
    );
  }, [recipientSearch, shareRecipients]);

  const selectedShareRecipient = useMemo(
    () =>
      shareRecipients.find(
        (recipient) => String(recipient.id) === String(shareForm.sharedWithUserId)
      ),
    [shareForm.sharedWithUserId, shareRecipients]
  );

  const loadFiles = useCallback(
    async (overrides = {}) => {
      const requestId = latestLoadRequestId.current + 1;
      latestLoadRequestId.current = requestId;

      try {
        const response = await api.get("/files", {
          params: {
            ...fileQueryParams,
            ...overrides,
          },
          headers: getAuthHeaders(),
        });

        if (requestId !== latestLoadRequestId.current) {
          return response.data;
        }

        setFiles(response.data.files || []);
        setPaginationMeta({
          totalFiles: response.data.totalFiles || 0,
          totalPages: Math.max(1, response.data.totalPages || 1),
        });

        return response.data;
      } catch (error) {
        console.error(error);

        if (requestId === latestLoadRequestId.current) {
          Swal.fire({
            icon: "error",
            title: "Files Error",
            text: "Failed to load files.",
            confirmButtonColor: "#dc3545",
          });
        }

        throw error;
      }
    },
    [fileQueryParams]
  );

  useEffect(() => {
    loadFiles().catch(() => {});
  }, [loadFiles]);

  useEffect(() => {
    return () => {
      if (preview.url) {
        window.URL.revokeObjectURL(preview.url);
      }
    };
  }, [preview.url]);

  useEffect(() => {
    if (!canModifyFiles) {
      return;
    }

    const loadShareRecipients = async () => {
      try {
        const response = await api.get("/files/share-recipients", {
          headers: getAuthHeaders(),
        });

        setShareRecipients(response.data || []);
      } catch (error) {
        console.error(error);
      }
    };

    loadShareRecipients();
  }, [canModifyFiles]);

  const closeUploadModal = useCallback(() => {
    closeUploadModalButtonRef.current?.click();
  }, []);

  const clearUploadSelection = useCallback(() => {
    setSelectedFile(null);

    if (fileInputRef.current) {
      fileInputRef.current.value = "";
    }
  }, []);

  const uploadedFileMatchesCurrentView = useCallback(
    (file) => {
      if (!file) {
        return false;
      }

      const normalizedSearchTerm = searchTerm.trim().toLowerCase();
      const fileName = (file.fileName || "").toLowerCase();

      if (normalizedSearchTerm && !fileName.includes(normalizedSearchTerm)) {
        return false;
      }

      if (statusFilter === STATUS_FILTERS.encrypted) {
        return file.isEncrypted;
      }

      if (statusFilter === STATUS_FILTERS.notEncrypted) {
        return !file.isEncrypted;
      }

      return true;
    },
    [searchTerm, statusFilter]
  );

  const sortFilesForCurrentView = useCallback(
    (filesToSort) => {
      return [...filesToSort].sort((firstFile, secondFile) => {
        if (sortBy === SORT_OPTIONS.oldest) {
          return new Date(firstFile.uploadedAt) - new Date(secondFile.uploadedAt);
        }

        if (sortBy === SORT_OPTIONS.nameAz) {
          return firstFile.fileName.localeCompare(secondFile.fileName);
        }

        if (sortBy === SORT_OPTIONS.nameZa) {
          return secondFile.fileName.localeCompare(firstFile.fileName);
        }

        return new Date(secondFile.uploadedAt) - new Date(firstFile.uploadedAt);
      });
    },
    [sortBy]
  );

  const insertUploadedFileIntoCurrentPage = useCallback(
    (uploadedFile) => {
      if (
        !uploadedFile ||
        !uploadedFileMatchesCurrentView(uploadedFile)
      ) {
        return false;
      }

      setFiles((previousFiles) =>
        sortFilesForCurrentView([
          uploadedFile,
          ...previousFiles.filter((file) => file.id !== uploadedFile.id),
        ]).slice(0, PAGE_SIZE)
      );
      setPaginationMeta((previousMeta) => {
        const nextTotalFiles = previousMeta.totalFiles + 1;

        return {
          totalFiles: nextTotalFiles,
          totalPages: Math.max(1, Math.ceil(nextTotalFiles / PAGE_SIZE)),
        };
      });

      return true;
    },
    [sortFilesForCurrentView, uploadedFileMatchesCurrentView]
  );

  const refreshAfterFileMutation = useCallback(async () => {
    await loadFiles();
  }, [loadFiles]);

  const openShareModal = useCallback((file) => {
    setFileToShare(file);
    setRecipientSearch("");
    setIsRecipientDropdownOpen(false);
    setShareForm({
      sharedWithUserId: "",
      permission: "Viewer",
      expirationDate: "",
      maxDownloads: "",
      watermark: false,
    });
  }, []);

  const handleShareFormChange = useCallback((event) => {
    const { name, type, checked, value } = event.target;

    setShareForm((currentShareForm) => ({
      ...currentShareForm,
      [name]: type === "checkbox" ? checked : value,
      ...(name === "permission" && value === "Viewer" ? { maxDownloads: "" } : {}),
    }));
  }, []);

  const selectShareRecipient = useCallback((recipient) => {
    setShareForm((currentShareForm) => ({
      ...currentShareForm,
      sharedWithUserId: String(recipient.id),
    }));
    setRecipientSearch("");
    setIsRecipientDropdownOpen(false);
  }, []);

  const shareFile = useCallback(async () => {
    if (!fileToShare || isSharing) {
      return;
    }

    if (!shareForm.sharedWithUserId) {
      Swal.fire({
        icon: "warning",
        title: "Recipient Required",
        text: "Please select a recipient.",
        confirmButtonColor: "#0d6efd",
      });
      return;
    }

    setIsSharing(true);

    try {
      await api.post(
        "/files/share",
        {
          fileId: fileToShare.id,
          sharedWithUserId: Number(shareForm.sharedWithUserId),
          permission: shareForm.permission,
          expirationDate: shareForm.expirationDate || null,
          maxDownloads:
            shareForm.permission === "Downloader" && shareForm.maxDownloads
              ? Number(shareForm.maxDownloads)
              : null,
          watermark: shareForm.watermark,
        },
        {
          headers: getAuthHeaders(),
        }
      );

      Swal.fire({
        icon: "success",
        title: "File Shared",
        text: "File shared successfully.",
        timer: 1600,
        showConfirmButton: false,
      });

      closeShareModalButtonRef.current?.click();
      setFileToShare(null);
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Share Failed",
        text: getErrorMessage(error, "Failed to share file."),
        confirmButtonColor: "#dc3545",
      });
    } finally {
      setIsSharing(false);
    }
  }, [fileToShare, isSharing, shareForm]);

  const encryptFile = useCallback(
    async (id) => {
      try {
        await api.post(
          `/files/encrypt/${id}`,
          {},
          {
            headers: getAuthHeaders(),
          }
        );

        Swal.fire({
          icon: "success",
          title: "File Encrypted",
          text: "The selected file has been encrypted successfully.",
          timer: 1500,
          showConfirmButton: false,
        });
        await refreshAfterFileMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Encryption Failed",
          text: getErrorMessage(error, "Failed to encrypt file."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterFileMutation]
  );

  const decryptFile = useCallback(
    async (id) => {
      try {
        await api.post(
          `/files/decrypt/${id}`,
          {},
          {
            headers: getAuthHeaders(),
          }
        );

        Swal.fire({
          icon: "success",
          title: "File Decrypted",
          text: "The selected file has been decrypted successfully.",
          timer: 1500,
          showConfirmButton: false,
        });
        await refreshAfterFileMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Decryption Failed",
          text: getErrorMessage(error, "Failed to decrypt file."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterFileMutation]
  );

  const downloadFile = useCallback(
    async (id, fileName) => {
      try {
        const response = await api.get(`/files/download/${id}`, {
          responseType: "blob",
          headers: getAuthHeaders(),
        });

        const url = window.URL.createObjectURL(new Blob([response.data]));
        const link = document.createElement("a");

        link.href = url;
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        window.URL.revokeObjectURL(url);
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Download Failed",
          text: "Unable to download the selected file.",
          confirmButtonColor: "#dc3545",
        });
      }
    },
    []
  );

  const viewFile = useCallback(async (file) => {
    if (!file) {
      return;
    }

    setPreview((currentPreview) => {
      if (currentPreview.url) {
        window.URL.revokeObjectURL(currentPreview.url);
      }

      return {
        ...emptyPreview,
        fileName: file.fileName,
        isLoading: true,
      };
    });

    try {
      const response = await api.get(`/files/view/${file.id}`, {
        responseType: "blob",
        headers: getAuthHeaders(),
      });

      const contentType = response.headers["content-type"] || "";
      const url = window.URL.createObjectURL(
        new Blob([response.data], { type: contentType })
      );

      setPreview({
        fileName: file.fileName,
        url,
        contentType,
        message: "",
        isLoading: false,
      });
    } catch (error) {
      console.error(error);
      setPreview({
        fileName: file.fileName,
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

  const refreshAfterArchive = useCallback(async () => {
    const data = await loadFiles();

    if (
      pageNumber > DEFAULT_PAGE_NUMBER &&
      data.files?.length === 0 &&
      data.totalFiles > 0
    ) {
      setPageNumber((currentPageNumber) =>
        Math.max(DEFAULT_PAGE_NUMBER, currentPageNumber - 1)
      );
    }
  }, [loadFiles, pageNumber]);

  const archiveFile = useCallback(async (file) => {
    if (!file || isArchiving) {
      return;
    }

    const result = await Swal.fire({
      title: "Archive File?",
      text: "The file will be moved to the Recycle Bin.",
      icon: "warning",
      showCancelButton: true,
      confirmButtonText: "Archive",
      cancelButtonText: "Cancel",
      confirmButtonColor: "#ffc107",
    });

    if (!result.isConfirmed) {
      return;
    }

    setIsArchiving(true);

    try {
      await api.delete(`/files/${file.id}`, {
        headers: getAuthHeaders(),
      });

      Swal.fire({
        icon: "success",
        title: "File Archived",
        text: "The file has been moved to the Recycle Bin.",
        timer: 1500,
        showConfirmButton: false,
      });

      await refreshAfterArchive();
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Archive Failed",
        text: getErrorMessage(error, "Failed to archive file."),
        confirmButtonColor: "#dc3545",
      });
    } finally {
      setIsArchiving(false);
    }
  }, [
    isArchiving,
    refreshAfterArchive,
  ]);

  const handleUpload = useCallback(async () => {
    if (!selectedFile || isUploading) {
      if (isUploading) {
        return;
      }

      Swal.fire({
        icon: "warning",
        title: "No File Selected",
        text: "Please select a file.",
        confirmButtonColor: "#0d6efd",
      });
      return;
    }

    const formData = new FormData();
    formData.append("file", selectedFile);
    setIsUploading(true);

    try {
      const response = await api.post("/files/upload", formData, {
        headers: {
          ...getAuthHeaders(),
          "Content-Type": "multipart/form-data",
        },
      });

      Swal.fire({
        icon: "success",
        title: "Upload Successful",
        text: "Your file has been uploaded.",
        timer: 1800,
        showConfirmButton: false,
      });

      clearUploadSelection();
      closeUploadModal();

      const uploadedFile = normalizeUploadedFile(
        response.data?.file || response.data?.File
      );

      await loadFiles();

      if (uploadedFile) {
        insertUploadedFileIntoCurrentPage(uploadedFile);
      }
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Upload Failed",
        text: "Unable to upload the selected file.",
        confirmButtonColor: "#dc3545",
      });
    } finally {
      setIsUploading(false);
    }
  }, [
    clearUploadSelection,
    closeUploadModal,
    insertUploadedFileIntoCurrentPage,
    isUploading,
    loadFiles,
    selectedFile,
  ]);

  const handleSearchChange = useCallback((event) => {
    setSearchTerm(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const handleStatusFilterChange = useCallback((event) => {
    setStatusFilter(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const handleSortChange = useCallback((event) => {
    setSortBy(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const handleFileSelectionChange = useCallback((event) => {
    setSelectedFile(event.target.files[0] || null);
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
            <h2 className="page-title">My Files</h2>
            <p className="page-subtitle">Upload, encrypt, share, preview, and download your secured files.</p>
          </div>
        </div>

        <div className="row g-2 toolbar">
          <div className="col-12 col-lg-5">
            <input
              type="text"
              className="form-control"
              placeholder="Search file..."
              value={searchTerm}
              onChange={handleSearchChange}
            />
          </div>

          <div className="col-12 col-sm-6 col-lg-2">
            <select
              className="form-select"
              value={statusFilter}
              onChange={handleStatusFilterChange}
            >
              <option value={STATUS_FILTERS.all}>All Files</option>
              <option value={STATUS_FILTERS.encrypted}>Encrypted</option>
              <option value={STATUS_FILTERS.notEncrypted}>Not Encrypted</option>
            </select>
          </div>

          <div className="col-12 col-sm-6 col-lg-2">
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

          {canModifyFiles && (
            <div className="col-12 col-lg-3">
              <button
              className="btn btn-primary w-100"
              data-bs-toggle="modal"
              data-bs-target="#uploadModal"
            >
                <i className="bi bi-upload" aria-hidden="true"></i>
                Upload File
              </button>
            </div>
          )}
        </div>

        <div className="card">
          <div className="card-body p-0">
            <div className="table-responsive">
              <table className="table table-striped table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th>File Name</th>
                    <th>Size (Bytes)</th>
                    <th>Status</th>
                    <th>Uploaded At</th>
                    <th className="actions-column">Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {files.length > 0 ? (
                    files.map((file) => (
                      <tr key={file.id}>
                        <td>{file.fileName}</td>
                        <td>{file.fileSize.toLocaleString()}</td>
                        <td>
                          {file.isEncrypted ? (
                            <span className="status-text status-success">Encrypted</span>
                          ) : (
                            <span className="status-text status-muted">
                              Not Encrypted
                            </span>
                          )}
                        </td>
                        <td>{new Date(file.uploadedAt).toLocaleString()}</td>
                        <td>
                          <div className="table-actions">
                            <button
                              className="btn-text-action"
                              data-bs-toggle="modal"
                              data-bs-target="#previewModal"
                              onClick={() => viewFile(file)}
                              title="View file"
                            >
                              <i className="bi bi-eye" aria-hidden="true"></i>
                              View
                            </button>

                            <button
                              className="btn-text-action"
                              onClick={() => downloadFile(file.id, file.fileName)}
                              title="Download file"
                            >
                              <i className="bi bi-download" aria-hidden="true"></i>
                              Download
                            </button>

                            {canModifyFiles && (
                              file.isEncrypted ? (
                                <button
                                  className="btn-text-action"
                                  onClick={() => decryptFile(file.id)}
                                  title="Decrypt file"
                                >
                                  <i className="bi bi-unlock" aria-hidden="true"></i>
                                  Decrypt
                                </button>
                              ) : (
                                <button
                                  className="btn-text-action"
                                  onClick={() => encryptFile(file.id)}
                                  title="Encrypt file"
                                >
                                  <i className="bi bi-lock" aria-hidden="true"></i>
                                  Encrypt
                                </button>
                              )
                            )}

                          {canModifyFiles && (
                              <button
                                className="btn-text-action"
                                onClick={() => archiveFile(file)}
                                title="Archive file"
                              >
                                <i className="bi bi-archive" aria-hidden="true"></i>
                                Archive
                              </button>
                          )}

                          {canModifyFiles && (
                            <button
                              className="btn-text-action"
                              data-bs-toggle="modal"
                              data-bs-target="#shareModal"
                              onClick={() => openShareModal(file)}
                              title="Share file"
                            >
                              <i className="bi bi-share" aria-hidden="true"></i>
                              Share
                            </button>
                          )}
                          </div>
                        </td>
                      </tr>
                    ))
                  ) : (
                    <tr>
                      <td colSpan="5" className="text-center py-4">
                        <div className="empty-state">
                          <span className="empty-state-icon">
                            <i className="bi bi-folder2-open" aria-hidden="true"></i>
                          </span>
                          <p className="empty-state-title">No files found</p>
                          <p className="empty-state-text">Try adjusting the search or upload a file to get started.</p>
                        </div>
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        <nav className="mt-3" aria-label="Files pagination">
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

        <div
          className="modal fade"
          id="uploadModal"
          tabIndex="-1"
          aria-hidden="true"
        >
          <div className="modal-dialog">
            <div className="modal-content">
              <div className="modal-header">
                <h5 className="modal-title">Upload File</h5>
                <button
                  ref={closeUploadModalButtonRef}
                  type="button"
                  className="btn-close"
                  data-bs-dismiss="modal"
                  aria-label="Close upload modal"
                ></button>
              </div>

              <div className="modal-body">
                <input
                  id="uploadFileInput"
                  ref={fileInputRef}
                  type="file"
                  className="form-control"
                  onChange={handleFileSelectionChange}
                />
              </div>

              <div className="modal-footer">
                <button
                  type="button"
                  className="btn btn-secondary"
                  data-bs-dismiss="modal"
                >
                  <i className="bi bi-x-lg" aria-hidden="true"></i>
                  Close
                </button>

                <button
                  type="button"
                  className="btn btn-primary"
                  onClick={handleUpload}
                  disabled={isUploading}
                >
                  <i className="bi bi-upload" aria-hidden="true"></i>
                  {isUploading ? "Uploading..." : "Upload"}
                </button>
              </div>
            </div>
          </div>
        </div>

        <div
          className="modal fade"
          id="shareModal"
          tabIndex="-1"
          aria-hidden="true"
        >
          <div className="modal-dialog">
            <div className="modal-content">
              <div className="modal-header">
                <h5 className="modal-title">Share File</h5>
                <button
                  ref={closeShareModalButtonRef}
                  type="button"
                  className="btn-close"
                  data-bs-dismiss="modal"
                  aria-label="Close share modal"
                ></button>
              </div>

              <div className="modal-body">
                <div className="mb-3">
                  <label className="form-label" htmlFor="shareRecipientSearch">
                    Recipient
                  </label>
                  <div className="share-recipient-dropdown">
                    <input
                      id="shareRecipientSearch"
                      className="form-control"
                      placeholder={
                        selectedShareRecipient
                          ? `${selectedShareRecipient.fullName} - ${selectedShareRecipient.departmentName}`
                          : "Search co-employee by name, email, or department..."
                      }
                      value={recipientSearch}
                      onChange={(event) => {
                        setRecipientSearch(event.target.value);
                        setIsRecipientDropdownOpen(true);
                      }}
                      onFocus={() => setIsRecipientDropdownOpen(true)}
                    />

                    {isRecipientDropdownOpen && (
                      <div className="share-recipient-menu border rounded shadow-sm bg-white">
                        {filteredShareRecipients.length > 0 ? (
                          filteredShareRecipients.map((recipient) => (
                            <button
                              key={recipient.id}
                              type="button"
                              className={`share-recipient-option ${
                                String(recipient.id) === String(shareForm.sharedWithUserId)
                                  ? "selected"
                                  : ""
                              }`}
                              onClick={() => selectShareRecipient(recipient)}
                            >
                              <span className="fw-semibold">{recipient.fullName}</span>
                              <span className="text-muted small">
                                {recipient.departmentName} - {recipient.email}
                              </span>
                            </button>
                          ))
                        ) : (
                          <div className="text-muted small px-3 py-2">
                            No matching co-employees found.
                          </div>
                        )}
                      </div>
                    )}
                  </div>
                  {selectedShareRecipient && (
                    <div className="form-text">
                      Selected: {selectedShareRecipient.fullName} - {selectedShareRecipient.departmentName}
                    </div>
                  )}
                </div>

                <div className="mb-3">
                  <label className="form-label" htmlFor="sharePermission">
                    Permission
                  </label>
                  <select
                    id="sharePermission"
                    name="permission"
                    className="form-select"
                    value={shareForm.permission}
                    onChange={handleShareFormChange}
                  >
                    <option value="Viewer">View Only</option>
                    <option value="Downloader">View + Download</option>
                  </select>
                </div>

                <div>
                  <label className="form-label" htmlFor="shareExpirationDate">
                    Expiration
                  </label>
                  <input
                    id="shareExpirationDate"
                    name="expirationDate"
                    type="date"
                    className="form-control"
                    value={shareForm.expirationDate}
                    onChange={handleShareFormChange}
                  />
                </div>

                {shareForm.permission === "Downloader" && (
                  <div className="mt-3">
                    <label className="form-label" htmlFor="shareMaxDownloads">
                      Download Limit
                    </label>
                    <input
                      id="shareMaxDownloads"
                      name="maxDownloads"
                      type="number"
                      min="1"
                      className="form-control"
                      placeholder="Leave blank for no limit"
                      value={shareForm.maxDownloads}
                      onChange={handleShareFormChange}
                    />
                    <div className="form-text">
                      Optional limit for how many times the recipient can download this shared file.
                    </div>
                  </div>
                )}

                <div className="form-check mt-3">
                  <input
                    id="shareWatermark"
                    name="watermark"
                    type="checkbox"
                    className="form-check-input"
                    checked={shareForm.watermark}
                    onChange={handleShareFormChange}
                  />
                  <label className="form-check-label" htmlFor="shareWatermark">
                    Apply watermark
                  </label>
                </div>
              </div>

              <div className="modal-footer">
                <button
                  type="button"
                  className="btn btn-secondary"
                  data-bs-dismiss="modal"
                >
                  <i className="bi bi-x-lg" aria-hidden="true"></i>
                  Cancel
                </button>

                <button
                  type="button"
                  className="btn btn-primary"
                  onClick={shareFile}
                  disabled={isSharing}
                >
                  <i className="bi bi-share" aria-hidden="true"></i>
                  {isSharing ? "Sharing..." : "Share"}
                </button>
              </div>
            </div>
          </div>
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

      </div>
    </>
  );
}

export default Files;
