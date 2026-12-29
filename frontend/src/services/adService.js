
import axios from "axios";

const api = axios.create({
  baseURL: "http://localhost:5174/api",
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

export const getGoogleAdsConnectUrl = () =>
  `${api.defaults.baseURL}/google-ads/connect`;

export const getMetaAdsConnectUrl = () =>
  `${api.defaults.baseURL}/meta-ads/connect`;

export const getLinkedInAdsConnectUrl = () =>
  `${api.defaults.baseURL}/linkedin-ads/connect`;

export const getLinkedInAdsAccounts = async () => {
  const response = await api.get("/linkedin-ads/accounts");
  return response.data;
};

export const getLinkedInAdsCampaignGroups = async (accountId) => {
  const response = await api.get(
    `/linkedin-ads/accounts/${encodeURIComponent(accountId)}/campaign-groups`
  );
  return response.data;
};

export const getLinkedInAdsCampaigns = async (accountId) => {
  const response = await api.get(
    `/linkedin-ads/accounts/${encodeURIComponent(accountId)}/campaigns`
  );
  return response.data;
};

export const createLinkedInAdsCampaign = async (payload) => {
  const response = await api.post("/linkedin-ads/campaigns", payload);
  return response.data;
};

export const updateLinkedInAdsCampaign = async (accountId, campaignId, payload) => {
  await api.put(
    `/linkedin-ads/accounts/${encodeURIComponent(accountId)}/campaigns/${encodeURIComponent(campaignId)}`,
    payload
  );
};

export const deleteLinkedInAdsCampaign = async (accountId, campaignId) => {
  await api.delete(
    `/linkedin-ads/accounts/${encodeURIComponent(accountId)}/campaigns/${encodeURIComponent(campaignId)}`
  );
};

export const disconnectLinkedInAds = async () => {
  await api.delete("/linkedin-ads/disconnect");
};

export const getMetaAdsAccounts = async () => {
  const response = await api.get("/meta-ads/accounts");
  return response.data;
};

export const disconnectMetaAds = async () => {
  await api.delete("/meta-ads/disconnect");
};

export const getMetaAdsCampaigns = async (accountId) => {
  const response = await api.get("/meta-ads/campaigns", {
    params: { accountId },
  });
  return response.data;
};

export const getMetaAdsReports = async (accountId, datePreset) => {
  const response = await api.get("/meta-ads/reports", {
    params: { accountId, datePreset },
  });
  return response.data;
};

export const createMetaAdsCampaign = async (payload) => {
  const response = await api.post("/meta-ads/campaigns", payload);
  return response.data;
};

export const updateMetaAdsCampaign = async (campaignId, payload) => {
  const response = await api.put(
    `/meta-ads/campaigns/${encodeURIComponent(campaignId)}`,
    payload
  );
  return response.data;
};

export const deleteMetaAdsCampaign = async (campaignId) => {
  await api.delete(
    `/meta-ads/campaigns/${encodeURIComponent(campaignId)}`
  );
};

export const getGoogleAdsAccounts = async () => {
  const response = await api.get("/google-ads/accounts");
  return response.data;
};

export const getGoogleAdsCustomerResources = async () => {
  const response = await api.get("/google-ads/customers");
  return response.data;
};

export const getGoogleAdsCampaigns = async (customerId) => {
  const response = await api.get(
    `/google-ads/campaigns/${encodeURIComponent(customerId)}`
  );
  return response.data;
};

export const updateGoogleAdsCampaign = async (campaignId, payload) => {
  const response = await api.put(
    `/google-ads/campaigns/${encodeURIComponent(campaignId)}`,
    payload
  );
  return response.data;
};

export default api;
