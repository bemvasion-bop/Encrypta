import axios from "axios";


const api = axios.create({
  baseURL:
    import.meta.env.MODE === "development"
      ? "http://localhost:5291/api"
      : "/api",

  timeout: 10000,
});

export const getAuthHeaders = () => ({
  Authorization: `Bearer ${localStorage.getItem("token")}`,
});

export const getCurrentUser = () => {
  const token = localStorage.getItem("token");

  if (!token) {
    return null;
  }

  try {
    const payload = JSON.parse(atob(token.split(".")[1]));

    return {
      userId:
        payload.UserId ||
        payload.nameid ||
        payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"],
      fullName:
        payload.unique_name ||
        payload.name ||
        payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"],
      email:
        payload.email ||
        payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress"],
      role:
        payload.Role ||
        payload.role ||
        payload["http://schemas.microsoft.com/ws/2008/06/identity/claims/role"],
      department: payload.Department || payload.department,
    };
  } catch (error) {
    console.error(error);
    return null;
  }
};

export default api;
