import { Navigate, Routes, Route } from "react-router-dom";

import Login from "./pages/Login";
import Dashboard from "./pages/Dashboard";
import Files from "./pages/Files";
import SharedWithMe from "./pages/SharedWithMe";
import SharedByMe from "./pages/SharedByMe";
import RecycleBin from "./pages/RecycleBin";
import ActivityLogs from "./pages/ActivityLogs";
import UserManagement from "./pages/UserManagement";
import AdminFiles from "./pages/AdminFiles";
import Departments from "./pages/Departments";
import Reports from "./pages/Reports";
import ChangePassword from "./pages/ChangePassword";
import Settings from "./pages/Settings";
import { getCurrentUser } from "./services/api";

function RoleRoute({ allowedRoles, children }) {
  const currentUser = getCurrentUser();

  if (!currentUser) {
    return <Navigate to="/" replace />;
  }

  if (!allowedRoles.includes(currentUser.role)) {
    return <Navigate to="/dashboard" replace />;
  }

  return children;
}

function App() {
  return (
    <Routes>
      <Route path="/" element={<Login />} />
      <Route path="/dashboard" element={<Dashboard />} />
      <Route path="/files" element={<RoleRoute allowedRoles={["Employee"]}><Files /></RoleRoute>} />
      <Route path="/shared-with-me" element={<RoleRoute allowedRoles={["Employee", "Auditor"]}><SharedWithMe /></RoleRoute>} />
      <Route path="/shared-by-me" element={<RoleRoute allowedRoles={["Employee"]}><SharedByMe /></RoleRoute>} />
      <Route path="/recycle-bin" element={<RoleRoute allowedRoles={["Employee"]}><RecycleBin /></RoleRoute>} />
      <Route path="/logs" element={<ActivityLogs />} />
      <Route path="/users" element={<RoleRoute allowedRoles={["Administrator"]}><UserManagement /></RoleRoute>} />
      <Route path="/admin-files" element={<RoleRoute allowedRoles={["Administrator"]}><AdminFiles /></RoleRoute>} />
      <Route path="/departments" element={<RoleRoute allowedRoles={["Administrator"]}><Departments /></RoleRoute>} />
      <Route path="/reports" element={<RoleRoute allowedRoles={["Administrator"]}><Reports /></RoleRoute>} />
      <Route path="/settings" element={<RoleRoute allowedRoles={["Administrator", "Employee", "Auditor"]}><Settings /></RoleRoute>} />
      <Route path="/change-password" element={<ChangePassword />} />
    </Routes>
  );
}

export default App;
