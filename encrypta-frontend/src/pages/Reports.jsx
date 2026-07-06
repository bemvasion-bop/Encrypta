import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  Bar,
  Doughnut,
  Line,
  Pie,
} from "react-chartjs-2";
import {
  ArcElement,
  BarElement,
  CategoryScale,
  Chart as ChartJS,
  Legend,
  LinearScale,
  LineElement,
  PointElement,
  Tooltip,
} from "chart.js";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders, getCurrentUser } from "../services/api";
import Swal from "sweetalert2";

ChartJS.register(
  ArcElement,
  BarElement,
  CategoryScale,
  Legend,
  LinearScale,
  LineElement,
  PointElement,
  Tooltip
);

const emptyDashboard = {
  totalUsers: 0,
  totalDepartments: 0,
  totalFiles: 0,
  encryptedFiles: 0,
  archivedFiles: 0,
  sharedFiles: 0,
  filesUploadedToday: 0,
  filesUploadedThisMonth: 0,
  filesDownloadedToday: 0,
  filesDownloadedThisMonth: 0,
  uploadsPerMonth: [],
  downloadsPerMonth: [],
};

const reportOptions = [
  { value: "dashboard", label: "Dashboard" },
  { value: "file-types", label: "File Types" },
  { value: "encryption-statistics", label: "Encryption Statistics" },
  { value: "activity-summary", label: "Activity Summary" },
  { value: "top-users", label: "Top Users" },
  { value: "top-departments", label: "Top Departments" },
  { value: "shared-files", label: "Shared Files" },
];

function Reports() {
  const currentUser = getCurrentUser();
  const role = currentUser?.role || "";
  const hasLoadedReports = useRef(false);
  const [filters, setFilters] = useState({
    dateFrom: "",
    dateTo: "",
    departmentId: "",
    roleId: "",
  });
  const [options, setOptions] = useState({ departments: [], roles: [] });
  const [activeReport, setActiveReport] = useState("dashboard");
  const [searchTerm, setSearchTerm] = useState("");
  const [loading, setLoading] = useState(false);
  const [dashboard, setDashboard] = useState(emptyDashboard);
  const [fileTypes, setFileTypes] = useState([]);
  const [encryption, setEncryption] = useState({
    encrypted: 0,
    notEncrypted: 0,
    archived: 0,
  });
  const [activitySummary, setActivitySummary] = useState([]);
  const [topUsers, setTopUsers] = useState([]);
  const [topDepartments, setTopDepartments] = useState([]);
  const [sharedFiles, setSharedFiles] = useState([]);

  const queryParams = useMemo(() => {
    const params = {};

    if (filters.dateFrom) params.dateFrom = filters.dateFrom;
    if (filters.dateTo) params.dateTo = filters.dateTo;
    if (filters.departmentId) params.departmentId = filters.departmentId;
    if (filters.roleId) params.roleId = filters.roleId;

    return params;
  }, [filters]);

  const applyReportResponse = (key, data) => {
    switch (key) {
      case "dashboard":
        setDashboard({ ...emptyDashboard, ...(data || {}) });
        break;
      case "fileTypes":
        setFileTypes(Array.isArray(data) ? data : []);
        break;
      case "encryption":
        setEncryption(data || {});
        break;
      case "activity":
        setActivitySummary(Array.isArray(data) ? data : []);
        break;
      case "users":
        setTopUsers(Array.isArray(data) ? data : []);
        break;
      case "departments":
        setTopDepartments(Array.isArray(data) ? data : []);
        break;
      case "shared":
        setSharedFiles(Array.isArray(data) ? data : []);
        break;
      default:
        break;
    }
  };

  const loadReports = useCallback(async () => {
    if (role === "Employee") {
      return;
    }

    setLoading(true);

    try {
      const headers = getAuthHeaders();
      const reportRequests = [
        { key: "dashboard", request: api.get("/reports/dashboard", { headers, params: queryParams }) },
        { key: "fileTypes", request: api.get("/reports/file-types", { headers, params: queryParams }) },
        { key: "encryption", request: api.get("/reports/encryption-statistics", { headers, params: queryParams }) },
        { key: "activity", request: api.get("/reports/activity-summary", { headers, params: queryParams }) },
        { key: "users", request: api.get("/reports/top-users", { headers, params: queryParams }) },
        { key: "departments", request: api.get("/reports/top-departments", { headers, params: queryParams }) },
        { key: "shared", request: api.get("/reports/shared-files", { headers, params: queryParams }) },
      ];

      const results = await Promise.allSettled(
        reportRequests.map((report) => report.request)
      );

      const successfulResults = results.filter((result) => result.status === "fulfilled");

      results.forEach((result, index) => {
        const report = reportRequests[index];

        if (result.status === "fulfilled") {
          applyReportResponse(report.key, result.value.data);
          return;
        }

        console.error(`Failed to load report section: ${report.key}`, result.reason);
      });

      if (successfulResults.length === 0) {
        Swal.fire("Error", "Failed to load reports.", "error");
      }
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Failed to load reports.", "error");
    } finally {
      setLoading(false);
    }
  }, [role, queryParams]);

  useEffect(() => {
    const loadOptions = async () => {
      try {
        const response = await api.get("/reports/filter-options", {
          headers: getAuthHeaders(),
        });

        setOptions(response.data || { departments: [], roles: [] });
      } catch (error) {
        console.error(error);
      }
    };

    loadOptions();

    if (!hasLoadedReports.current) {
      hasLoadedReports.current = true;
      loadReports();
    }
  }, [loadReports]);

  const updateFilter = (event) => {
    const { name, value } = event.target;
    setFilters((current) => ({ ...current, [name]: value }));
  };

  const exportReport = async (format) => {
    try {
      const response = await api.get(`/reports/export/${activeReport}`, {
        headers: getAuthHeaders(),
        params: { ...queryParams, format },
        responseType: "blob",
      });

      const extension = format === "pdf" ? "pdf" : "xls";
      const url = URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement("a");
      link.href = url;
      link.download = `${activeReport}-${new Date().toISOString().slice(0, 10)}.${extension}`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);

      Swal.fire("Export Ready", `The ${format.toUpperCase()} report was downloaded.`, "success");
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Failed to export report.", "error");
    }
  };

  const filteredRows = (rows, fields) => {
    const term = searchTerm.trim().toLowerCase();

    if (!term) {
      return rows;
    }

    return rows.filter((row) =>
      fields.some((field) =>
        String(row[field] ?? "").toLowerCase().includes(term)
      )
    );
  };

  const cardItems = [
    { label: "Total Users", value: dashboard.totalUsers },
    { label: "Total Files", value: dashboard.totalFiles },
    { label: "Encrypted Files", value: dashboard.encryptedFiles },
    { label: "Archived Files", value: dashboard.archivedFiles },
    { label: "Files Shared", value: dashboard.sharedFiles },
    { label: "Today's Uploads", value: dashboard.filesUploadedToday },
  ];

  const encryptionChart = {
    labels: ["Encrypted", "Not Encrypted"],
    datasets: [
      {
        data: [encryption.encrypted || 0, encryption.notEncrypted || 0],
        backgroundColor: ["#0d6efd", "#6c757d"],
      },
    ],
  };

  const departmentChart = {
    labels: topDepartments.map((item) => item.department),
    datasets: [
      {
        label: "Files",
        data: topDepartments.map((item) => item.totalFiles),
        backgroundColor: "#198754",
      },
    ],
  };

  const userChart = {
    labels: topUsers.map((item) => item.user),
    datasets: [
      {
        label: "Activities",
        data: topUsers.map((item) => item.activityCount),
        backgroundColor: "#0dcaf0",
      },
    ],
  };

  const fileTypeChart = {
    labels: fileTypes.map((item) => item.label),
    datasets: [
      {
        data: fileTypes.map((item) => item.count),
        backgroundColor: [
          "#0d6efd",
          "#198754",
          "#ffc107",
          "#dc3545",
          "#6f42c1",
          "#20c997",
          "#6c757d",
        ],
      },
    ],
  };

  const uploadsChart = buildMonthlyChart("Uploads", dashboard.uploadsPerMonth, "#0d6efd");
  const downloadsChart = buildMonthlyChart("Downloads", dashboard.downloadsPerMonth, "#dc3545");

  const chartOptions = {
    responsive: true,
    maintainAspectRatio: false,
    plugins: {
      legend: {
        position: "bottom",
      },
    },
  };

  if (role === "Employee") {
    return (
      <>
        <Navbar />
        <div className="container mt-4">
          <div className="alert alert-danger">
            Employees do not have access to Reports.
          </div>
        </div>
      </>
    );
  }

  return (
    <>
      <Navbar />

      <div className="container mt-4 mb-5">
        <div className="page-header">
          <div>
            <h2 className="page-title">Reports & Analytics</h2>
            <p className="page-subtitle">{role} reporting workspace</p>
          </div>

          <div className="d-flex flex-wrap gap-2 align-items-end">
            <div>
              <label className="form-label small mb-1" htmlFor="activeReport">
                Current Report
              </label>
              <select
                id="activeReport"
                className="form-select"
                value={activeReport}
                onChange={(event) => setActiveReport(event.target.value)}
              >
                {reportOptions.map((option) => (
                  <option key={option.value} value={option.value}>
                    {option.label}
                  </option>
                ))}
              </select>
            </div>

            <button
              className="btn btn-outline-danger"
              type="button"
              onClick={() => exportReport("pdf")}
            >
              <i className="bi bi-filetype-pdf" aria-hidden="true"></i>
              Export PDF
            </button>

            <button
              className="btn btn-outline-success"
              type="button"
              onClick={() => exportReport("excel")}
            >
              <i className="bi bi-file-earmark-spreadsheet" aria-hidden="true"></i>
              Export Excel
            </button>
          </div>
        </div>

        <div className="card mb-4">
          <div className="card-body">
            <div className="row g-3 align-items-end">
              <div className="col-12 col-md-3">
                <label className="form-label" htmlFor="dateFrom">
                  Date From
                </label>
                <input
                  id="dateFrom"
                  name="dateFrom"
                  type="date"
                  className="form-control"
                  value={filters.dateFrom}
                  onChange={updateFilter}
                />
              </div>

              <div className="col-12 col-md-3">
                <label className="form-label" htmlFor="dateTo">
                  Date To
                </label>
                <input
                  id="dateTo"
                  name="dateTo"
                  type="date"
                  className="form-control"
                  value={filters.dateTo}
                  onChange={updateFilter}
                />
              </div>

              <div className="col-12 col-md-2">
                <label className="form-label" htmlFor="departmentId">
                  Department
                </label>
                <select
                  id="departmentId"
                  name="departmentId"
                  className="form-select"
                  value={filters.departmentId}
                  onChange={updateFilter}
                >
                  <option value="">All</option>
                  {(options.departments || []).map((department) => (
                    <option key={department.id} value={department.id}>
                      {department.departmentName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="col-12 col-md-2">
                <label className="form-label" htmlFor="roleId">
                  Role
                </label>
                <select
                  id="roleId"
                  name="roleId"
                  className="form-select"
                  value={filters.roleId}
                  onChange={updateFilter}
                >
                  <option value="">All</option>
                  {(options.roles || []).map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.roleName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="col-12 col-md-2">
                <button
                  className="btn btn-primary w-100"
                  type="button"
                  onClick={loadReports}
                  disabled={loading}
                >
                  <i className="bi bi-bar-chart" aria-hidden="true"></i>
                  {loading ? "Generating..." : "Generate Report"}
                </button>
              </div>
            </div>
          </div>
        </div>

        <div className="row g-3 mb-4">
          {cardItems.map((card) => (
            <div className="col-6 col-lg-2" key={card.label}>
              <div className="card stat-card h-100">
                <div className="card-body">
                  <span className="stat-icon">
                    <i className="bi bi-clipboard-data" aria-hidden="true"></i>
                  </span>
                  <div>
                    <div className="stat-label">{card.label}</div>
                    <h2 className="stat-value">{card.value || 0}</h2>
                  </div>
                </div>
              </div>
            </div>
          ))}
        </div>

        <div className="row g-3">
          <ChartCard title="Encrypted vs Not Encrypted" hasData={hasChartData(encryptionChart)}>
            <Pie data={encryptionChart} options={chartOptions} />
          </ChartCard>

          <ChartCard title="Files per Department" hasData={hasChartData(departmentChart)}>
            <Bar data={departmentChart} options={chartOptions} />
          </ChartCard>

          <ChartCard title="Most Active Users" hasData={hasChartData(userChart)}>
            <Bar data={userChart} options={chartOptions} />
          </ChartCard>

          <ChartCard title="File Types" hasData={hasChartData(fileTypeChart)}>
            <Doughnut data={fileTypeChart} options={chartOptions} />
          </ChartCard>

          <ChartCard title="Uploads per Month" hasData={hasChartData(uploadsChart)}>
            <Line data={uploadsChart} options={chartOptions} />
          </ChartCard>

          <ChartCard title="Downloads per Month" hasData={hasChartData(downloadsChart)}>
            <Line data={downloadsChart} options={chartOptions} />
          </ChartCard>
        </div>

        <div className="d-flex flex-column flex-md-row justify-content-between gap-2 mt-4 mb-3">
          <h4 className="mb-0">Report Tables</h4>
          <input
            className="form-control reports-search"
            type="search"
            placeholder="Search reports"
            value={searchTerm}
            onChange={(event) => setSearchTerm(event.target.value)}
          />
        </div>

        <div className="row g-3">
          <div className="col-12 col-xl-4">
            <ReportTable
              title="Activity Summary"
              headers={["Action", "Count"]}
              rows={filteredRows(activitySummary, ["label", "count"])}
              renderRow={(item) => (
                <tr key={item.label}>
                  <td>{item.label}</td>
                  <td>{item.count}</td>
                </tr>
              )}
            />
          </div>

          <div className="col-12 col-xl-4">
            <ReportTable
              title="Top Users"
              headers={["User", "Department", "Role", "Activity Count"]}
              rows={filteredRows(topUsers, ["user", "department", "role", "activityCount"])}
              renderRow={(item) => (
                <tr key={`${item.user}-${item.role}`}>
                  <td>{item.user}</td>
                  <td>{item.department}</td>
                  <td>{item.role}</td>
                  <td>{item.activityCount}</td>
                </tr>
              )}
            />
          </div>

          <div className="col-12 col-xl-4">
            <ReportTable
              title="Top Shared Files"
              headers={["Filename", "Owner", "Share Count"]}
              rows={filteredRows(sharedFiles, ["filename", "owner", "shareCount"])}
              renderRow={(item) => (
                <tr key={`${item.filename}-${item.owner}`}>
                  <td>{item.filename}</td>
                  <td>{item.owner}</td>
                  <td>{item.shareCount}</td>
                </tr>
              )}
            />
          </div>
        </div>

      </div>
    </>
  );
}

function ChartCard({ title, children, hasData }) {
  return (
    <div className="col-12 col-xl-4">
      <div className="card h-100">
        <div className="card-body">
          <h5 className="mb-3">{title}</h5>
          <div className="reports-chart">
            {hasData ? (
              children
            ) : (
              <div className="d-flex h-100 align-items-center justify-content-center text-muted">
                <div className="empty-state">
                  <span className="empty-state-icon">
                    <i className="bi bi-graph-up" aria-hidden="true"></i>
                  </span>
                  <p className="empty-state-title">No data available</p>
                  <p className="empty-state-text">Generate reports after activity is available.</p>
                </div>
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}

function ReportTable({ title, headers, rows, renderRow }) {
  return (
    <div className="card h-100">
      <div className="card-body">
        <h5 className="mb-3">{title}</h5>
        <div className="table-responsive">
          <table className="table table-sm table-striped table-hover align-middle">
            <thead>
              <tr>
                {headers.map((header) => (
                  <th key={header}>{header}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.length > 0 ? (
                rows.map(renderRow)
              ) : (
                <tr>
                  <td colSpan={headers.length} className="text-muted text-center py-3">
                    <div className="empty-state">
                      <span className="empty-state-icon">
                        <i className="bi bi-table" aria-hidden="true"></i>
                      </span>
                      <p className="empty-state-title">No data found</p>
                      <p className="empty-state-text">Try different filters or a broader search.</p>
                    </div>
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}

function buildMonthlyChart(label, rows = [], color) {
  return {
    labels: rows.map((item) => item.month),
    datasets: [
      {
        label,
        data: rows.map((item) => item.count),
        borderColor: color,
        backgroundColor: color,
        tension: 0.25,
      },
    ],
  };
}

function hasChartData(chart) {
  return chart.datasets.some((dataset) =>
    dataset.data.some((value) => Number(value) > 0)
  );
}

export default Reports;
