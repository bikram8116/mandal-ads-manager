
import axios from "axios";

const api = axios.create({
  baseURL: "http://localhost:5000/api",
  headers: {
    "Content-Type": "application/json",
  },
});

export const getCampaigns = async () => {
  const response = await api.get("/campaigns");
  return response.data;
};

export const createCampaign = async (payload) => {
  const response = await api.post("/campaigns", payload);
  return response.data;
};

export default api;
