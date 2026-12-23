import { useCallback, useEffect, useState } from "react";
import {
  createMetaAdsCampaign,
  disconnectMetaAds,
  getMetaAdsAccounts,
  getMetaAdsCampaigns,
  getMetaAdsConnectUrl,
  getMetaAdsReports,
  updateMetaAdsCampaign,
} from "../services/adService";

const objectives = [
  { value: "OUTCOME_AWARENESS", label: "Awareness" },
  { value: "OUTCOME_TRAFFIC", label: "Traffic" },
  { value: "OUTCOME_ENGAGEMENT", label: "Engagement" },
  { value: "OUTCOME_LEADS", label: "Leads" },
  { value: "OUTCOME_APP_PROMOTION", label: "App promotion" },
  { value: "OUTCOME_SALES", label: "Sales" },
];

const specialAdCategories = [
  { value: "HOUSING", label: "Housing" },
  { value: "EMPLOYMENT", label: "Employment" },
  {
    value: "FINANCIAL_PRODUCTS_SERVICES",
    label: "Financial products and services",
  },
  {
    value: "ISSUES_ELECTIONS_POLITICS",
    label: "Social issues, elections, or politics",
  },
];

const reportPeriods = [
  { value: "last_7d", label: "Last 7 days" },
  { value: "last_30d", label: "Last 30 days" },
  { value: "last_90d", label: "Last 90 days" },
  { value: "this_month", label: "This month" },
  { value: "last_month", label: "Last month" },
];

const createCampaignForm = () => ({
  name: "",
  objective: "OUTCOME_TRAFFIC",
  status: "PAUSED",
  specialAdCategories: [],
});

function getErrorMessage(error) {
  return (
    error.response?.data?.detail ||
    error.response?.data?.title ||
    (typeof error.response?.data === "string" ? error.response.data : null) ||
    "Could not reach the API. Check that the backend is running."
  );
}

function getAccountStatus(status) {
  const statuses = {
    1: "Active",
    2: "Disabled",
    3: "Unsettled",
    7: "Pending review",
    8: "Pending settlement",
    9: "In grace period",
    100: "Pending closure",
    101: "Closed",
    201: "Any active",
    202: "Any closed",
  };

  return statuses[status] ?? (status == null ? "Unknown" : `Status ${status}`);
}

function getOAuthNotice() {
  const result = new URLSearchParams(window.location.search).get("metaAds");
  if (result === "connected") {
    return "Meta Ads account connected successfully.";
  }

  if (result === "denied") {
    return "Meta Ads authorization was cancelled.";
  }

  return "";
}

function formatCampaignValue(value) {
  return value ? value.replaceAll("_", " ") : "—";
}

function formatMetric(value, maximumFractionDigits = 0) {
  const number = Number(value);
  return Number.isFinite(number)
    ? number.toLocaleString(undefined, { maximumFractionDigits })
    : "—";
}

function formatSpend(value, currency) {
  if (value == null) {
    return "—";
  }

  return `${currency ? `${currency} ` : ""}${formatMetric(value, 2)}`;
}

export default function MetaAds() {
  const [accounts, setAccounts] = useState([]);
  const [selectedAccount, setSelectedAccount] = useState("");
  const [connectionState, setConnectionState] = useState("loading");
  const [disconnecting, setDisconnecting] = useState(false);
  const [pageError, setPageError] = useState("");
  const [notice, setNotice] = useState(getOAuthNotice);
  const [campaignResult, setCampaignResult] = useState(null);
  const [reloadCampaigns, setReloadCampaigns] = useState(0);
  const [reportDatePreset, setReportDatePreset] = useState("last_30d");
  const [reportResult, setReportResult] = useState(null);
  const [reloadReports, setReloadReports] = useState(0);
  const [showCreateForm, setShowCreateForm] = useState(false);
  const [campaignForm, setCampaignForm] = useState(createCampaignForm);
  const [creatingCampaign, setCreatingCampaign] = useState(false);
  const [createCampaignError, setCreateCampaignError] = useState("");
  const [editingCampaign, setEditingCampaign] = useState(null);
  const [editCampaignName, setEditCampaignName] = useState("");
  const [editCampaignStatus, setEditCampaignStatus] = useState("PAUSED");
  const [savingCampaign, setSavingCampaign] = useState(false);
  const [editCampaignError, setEditCampaignError] = useState("");

  const applyAccounts = useCallback((response) => {
    const nextAccounts = Array.isArray(response.accounts)
      ? response.accounts
      : [];
    setAccounts(nextAccounts);
    setSelectedAccount((current) =>
      nextAccounts.some((account) => account.id === current)
        ? current
        : (nextAccounts[0]?.id ?? "")
    );
    setConnectionState("connected");
  }, []);

  const handleAccountsError = useCallback((error) => {
    setAccounts([]);
    setSelectedAccount("");

    if (error.response?.status === 409) {
      setConnectionState("disconnected");
    } else {
      setConnectionState("error");
      setPageError(getErrorMessage(error));
    }
  }, []);

  const loadAccounts = useCallback(
    () => getMetaAdsAccounts().then(applyAccounts).catch(handleAccountsError),
    [applyAccounts, handleAccountsError]
  );

  const refreshAccounts = useCallback(() => {
    setConnectionState("loading");
    setPageError("");
    void loadAccounts();
  }, [loadAccounts]);

  const handleDisconnect = async () => {
    const confirmed = window.confirm(
      "Disconnect Meta Ads? This removes the saved access token from this workspace but does not revoke permissions in Meta."
    );
    if (!confirmed) {
      return;
    }

    setDisconnecting(true);
    setPageError("");
    try {
      await disconnectMetaAds();
      setAccounts([]);
      setSelectedAccount("");
      setCampaignResult(null);
      setReportResult(null);
      setConnectionState("disconnected");
      setNotice("Meta Ads account disconnected.");
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setDisconnecting(false);
    }
  };

  useEffect(() => {
    if (new URLSearchParams(window.location.search).has("metaAds")) {
      window.history.replaceState({}, "", window.location.pathname);
    }
    loadAccounts();
  }, [loadAccounts]);

  useEffect(() => {
    if (!selectedAccount) {
      return undefined;
    }

    let isCurrent = true;
    getMetaAdsCampaigns(selectedAccount)
      .then((response) => {
        if (isCurrent) {
          setCampaignResult({
            accountId: selectedAccount,
            requestId: reloadCampaigns,
            campaigns: Array.isArray(response.campaigns)
              ? response.campaigns
              : [],
            error: "",
          });
        }
      })
      .catch((error) => {
        if (isCurrent) {
          setCampaignResult({
            accountId: selectedAccount,
            requestId: reloadCampaigns,
            campaigns: [],
            error: getErrorMessage(error),
          });
        }
      });

    return () => {
      isCurrent = false;
    };
  }, [selectedAccount, reloadCampaigns]);

  useEffect(() => {
    if (!selectedAccount) {
      return undefined;
    }

    let isCurrent = true;
    getMetaAdsReports(selectedAccount, reportDatePreset)
      .then((response) => {
        if (isCurrent) {
          setReportResult({
            accountId: selectedAccount,
            datePreset: reportDatePreset,
            requestId: reloadReports,
            insights: Array.isArray(response.insights)
              ? response.insights
              : [],
            error: "",
          });
        }
      })
      .catch((error) => {
        if (isCurrent) {
          setReportResult({
            accountId: selectedAccount,
            datePreset: reportDatePreset,
            requestId: reloadReports,
            insights: [],
            error: getErrorMessage(error),
          });
        }
      });

    return () => {
      isCurrent = false;
    };
  }, [selectedAccount, reportDatePreset, reloadReports]);

  const connected = connectionState === "connected";
  const selectedAccountDetails = accounts.find(
    (account) => account.id === selectedAccount
  );
  const campaignResultIsCurrent =
    campaignResult?.accountId === selectedAccount &&
    campaignResult.requestId === reloadCampaigns;
  const campaigns = campaignResultIsCurrent ? campaignResult.campaigns : [];
  const campaignsError = campaignResultIsCurrent ? campaignResult.error : "";
  const campaignsLoading = Boolean(selectedAccount) && !campaignResultIsCurrent;
  const reportResultIsCurrent =
    reportResult?.accountId === selectedAccount &&
    reportResult.datePreset === reportDatePreset &&
    reportResult.requestId === reloadReports;
  const reports = reportResultIsCurrent ? reportResult.insights : [];
  const reportsError = reportResultIsCurrent ? reportResult.error : "";
  const reportsLoading = Boolean(selectedAccount) && !reportResultIsCurrent;
  const reportTotals = reports.reduce(
    (totals, report) => ({
      impressions: totals.impressions + (Number(report.impressions) || 0),
      clicks: totals.clicks + (Number(report.clicks) || 0),
      spend: totals.spend + (Number(report.spend) || 0),
    }),
    { impressions: 0, clicks: 0, spend: 0 }
  );
  const reportCtr = reportTotals.impressions
    ? (reportTotals.clicks / reportTotals.impressions) * 100
    : 0;

  const updateCampaignForm = (key, value) => {
    setCampaignForm((current) => ({ ...current, [key]: value }));
  };

  const toggleSpecialAdCategory = (category) => {
    setCampaignForm((current) => ({
      ...current,
      specialAdCategories: current.specialAdCategories.includes(category)
        ? current.specialAdCategories.filter((item) => item !== category)
        : [...current.specialAdCategories, category],
    }));
  };

  const submitCampaign = async (event) => {
    event.preventDefault();
    setCreatingCampaign(true);
    setCreateCampaignError("");

    try {
      const campaign = await createMetaAdsCampaign({
        accountId: selectedAccount,
        name: campaignForm.name.trim(),
        objective: campaignForm.objective,
        status: campaignForm.status,
        specialAdCategories: campaignForm.specialAdCategories,
      });
      setNotice(`Campaign created successfully (ID ${campaign.id}).`);
      setCampaignForm(createCampaignForm());
      setShowCreateForm(false);
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setCreateCampaignError(getErrorMessage(error));
    } finally {
      setCreatingCampaign(false);
    }
  };

  const startEditingCampaign = (campaign) => {
    setEditingCampaign(campaign);
    setEditCampaignName(campaign.name || "");
    setEditCampaignStatus(campaign.status || "PAUSED");
    setEditCampaignError("");
  };

  const closeCampaignEditor = () => {
    if (!savingCampaign) {
      setEditingCampaign(null);
      setEditCampaignError("");
    }
  };

  const submitCampaignUpdate = async (event) => {
    event.preventDefault();
    const updates = {};
    const name = editCampaignName.trim();

    if (name !== (editingCampaign.name || "")) {
      updates.name = name;
    }
    if (editCampaignStatus !== (editingCampaign.status || "PAUSED")) {
      updates.status = editCampaignStatus;
    }
    if (Object.keys(updates).length === 0) {
      setEditCampaignError("Change the campaign name or status before saving.");
      return;
    }

    setSavingCampaign(true);
    setEditCampaignError("");
    try {
      await updateMetaAdsCampaign(editingCampaign.id, updates);
      setEditingCampaign(null);
      setNotice("Campaign updated successfully.");
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setEditCampaignError(getErrorMessage(error));
    } finally {
      setSavingCampaign(false);
    }
  };

  return (
    <div className="google-ads-dashboard">
      <header className="campaign-header google-dashboard-header">
        <div>
          <span className="campaign-eyebrow">META ADS · LIVE ACCOUNT</span>
          <h1>Ad accounts</h1>
          <p className="campaign-subtitle">
            Connect Meta to view the Facebook and Instagram ad accounts you can access.
          </p>
        </div>
        <div className="google-dashboard-actions">
          <a className="google-primary-button" href={getMetaAdsConnectUrl()}>
            {connected ? "Reconnect account" : "Connect Meta Ads"}
          </a>
          <button
            className="google-secondary-button"
            type="button"
            onClick={refreshAccounts}
            disabled={connectionState === "loading" || disconnecting}
          >
            {connectionState === "loading"
              ? "Checking..."
              : disconnecting
                ? "Disconnecting..."
                : "Refresh"}
          </button>
          {(connected || connectionState === "error") && (
            <button
              className="google-secondary-button meta-disconnect-button"
              type="button"
              onClick={handleDisconnect}
              disabled={disconnecting}
            >
              {disconnecting ? "Disconnecting..." : "Disconnect"}
            </button>
          )}
        </div>
      </header>

      {notice && (
        <div className="google-notice" role="status">
          <span>{notice}</span>
          <button
            type="button"
            onClick={() => setNotice("")}
            aria-label="Dismiss"
          >
            ×
          </button>
        </div>
      )}
      {pageError && (
        <div className="google-error" role="alert">
          {pageError}
        </div>
      )}

      <section className="google-summary-grid" aria-label="Meta Ads summary">
        <article className="google-summary-card">
          <span className="google-summary-label">CONNECTION</span>
          <strong className={`google-connection-state state-${connectionState}`}>
            <span className="google-connection-dot" />
            {connectionState === "loading"
              ? "Checking"
              : connected
                ? "Connected"
                : connectionState === "disconnected"
                  ? "Not connected"
                  : "Unavailable"}
          </strong>
        </article>
        <article className="google-summary-card">
          <span className="google-summary-label">ACCESSIBLE AD ACCOUNTS</span>
          <strong>{connected ? accounts.length : "—"}</strong>
        </article>
        <article className="google-summary-card">
          <span className="google-summary-label">CAMPAIGNS IN ACCOUNT</span>
          <strong>
            {selectedAccount
              ? (campaignResultIsCurrent && !campaignsError
                ? campaigns.length
                : "—")
              : "—"}
          </strong>
        </article>
      </section>

      <section className="google-account-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">ACCOUNT</span>
            <h2>Choose an ad account</h2>
          </div>
          {connected && accounts.length > 0 && (
            <label className="google-account-picker">
              <span className="visually-hidden">Meta Ads account</span>
              <select
                className="google-input"
                value={selectedAccount}
                onChange={(event) => setSelectedAccount(event.target.value)}
                disabled={creatingCampaign}
              >
                {accounts.map((account) => (
                  <option key={account.id} value={account.id}>
                    {account.name || account.id}
                  </option>
                ))}
              </select>
            </label>
          )}
        </div>

        {connectionState === "loading" && (
          <p className="google-muted-copy" role="status">
            Checking the Meta Ads connection…
          </p>
        )}
        {connectionState === "disconnected" && (
          <p className="google-muted-copy">
            Connect a Meta account to load accessible ad accounts.
          </p>
        )}
        {connected && accounts.length === 0 && (
          <p className="google-muted-copy">
            Connected, but Meta returned no accessible ad accounts.
          </p>
        )}
        {selectedAccountDetails && (
          <div className="google-account-details meta-account-details">
            <span>
              Selected account
              <strong>{selectedAccountDetails.name || selectedAccountDetails.id}</strong>
            </span>
            <span>
              Account ID
              <strong>
                {selectedAccountDetails.accountId || selectedAccountDetails.id}
              </strong>
            </span>
            <span>
              Currency
              <strong>{selectedAccountDetails.currency || "—"}</strong>
            </span>
            <span>
              Time zone
              <strong>{selectedAccountDetails.timeZoneName || "—"}</strong>
            </span>
            <span>
              Status
              <strong>{getAccountStatus(selectedAccountDetails.accountStatus)}</strong>
            </span>
          </div>
        )}
      </section>

      <section className="google-campaign-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">META ADS ACCOUNT</span>
            <h2>Campaigns</h2>
          </div>
          <div className="google-dashboard-actions">
            {selectedAccount && (
              <>
                <button
                  className="google-secondary-button"
                  type="button"
                  onClick={() => setReloadCampaigns((current) => current + 1)}
                  disabled={campaignsLoading}
                >
                  {campaignsLoading ? "Loading..." : "Refresh campaigns"}
                </button>
                <button
                  className="google-primary-button"
                  type="button"
                  disabled={creatingCampaign}
                  onClick={() => {
                    setCreateCampaignError("");
                    setShowCreateForm((current) => !current);
                  }}
                >
                  {showCreateForm ? "Cancel" : "Create campaign"}
                </button>
              </>
            )}
          </div>
        </div>

        {!selectedAccount ? (
          <div className="google-empty-state">
            <strong>Connect and select an account</strong>
            <span>Your Meta Ads campaigns will appear here.</span>
          </div>
        ) : campaignsError ? (
          <div className="google-error google-table-message" role="alert">
            {campaignsError}
          </div>
        ) : campaignsLoading ? (
          <div className="google-table-message google-muted-copy" role="status">
            Loading campaigns…
          </div>
        ) : campaigns.length === 0 ? (
          <div className="google-empty-state">
            <strong>No campaigns found</strong>
            <span>This Meta Ads account has no campaigns.</span>
          </div>
        ) : (
          <div className="google-live-table-wrap">
            <table className="campaign-table google-live-table">
              <thead>
                <tr>
                  <th>Campaign</th>
                  <th>Objective</th>
                  <th>Status</th>
                  <th>Created</th>
                  <th><span className="visually-hidden">Actions</span></th>
                </tr>
              </thead>
              <tbody>
                {campaigns.map((campaign) => {
                  const status = campaign.effectiveStatus || campaign.status;
                  return (
                    <tr key={campaign.id}>
                      <td>
                        <strong className="google-live-campaign-name">
                          {campaign.name || "Untitled campaign"}
                        </strong>
                        <span className="google-campaign-id">ID {campaign.id}</span>
                      </td>
                      <td>{formatCampaignValue(campaign.objective)}</td>
                      <td>
                        <span
                          className={`campaign-status status-${(status || "unknown").toLowerCase()}`}
                        >
                          {formatCampaignValue(status)}
                        </span>
                      </td>
                      <td>{campaign.createdTime?.split("T")[0] || "—"}</td>
                      <td>
                        <button
                          type="button"
                          className="google-text-button"
                          onClick={() => startEditingCampaign(campaign)}
                          disabled={savingCampaign}
                        >
                          Edit
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="google-campaign-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">PERFORMANCE</span>
            <h2>Campaign insights</h2>
          </div>
          <div className="google-dashboard-actions meta-report-controls">
            <label className="google-account-picker">
              <span className="visually-hidden">Reporting period</span>
              <select
                className="google-input"
                value={reportDatePreset}
                onChange={(event) => setReportDatePreset(event.target.value)}
                disabled={!selectedAccount}
              >
                {reportPeriods.map((period) => (
                  <option key={period.value} value={period.value}>
                    {period.label}
                  </option>
                ))}
              </select>
            </label>
            <button
              className="google-secondary-button"
              type="button"
              onClick={() => setReloadReports((current) => current + 1)}
              disabled={!selectedAccount || reportsLoading}
            >
              {reportsLoading ? "Loading..." : "Refresh insights"}
            </button>
          </div>
        </div>

        {!selectedAccount ? (
          <div className="google-empty-state">
            <strong>Connect and select an account</strong>
            <span>Campaign performance metrics will appear here.</span>
          </div>
        ) : reportsError ? (
          <div className="google-error google-table-message" role="alert">
            {reportsError}
          </div>
        ) : reportsLoading ? (
          <div className="google-table-message google-muted-copy" role="status">
            Loading campaign insights…
          </div>
        ) : reports.length === 0 ? (
          <div className="google-empty-state">
            <strong>No campaign insights found</strong>
            <span>
              Meta returned no delivery data for this account and reporting period.
            </span>
          </div>
        ) : (
          <>
            <div className="meta-insights-summary">
              <article className="meta-insight-card">
                <span>SPEND</span>
                <strong>
                  {formatSpend(reportTotals.spend, selectedAccountDetails?.currency)}
                </strong>
              </article>
              <article className="meta-insight-card">
                <span>IMPRESSIONS</span>
                <strong>{formatMetric(reportTotals.impressions)}</strong>
              </article>
              <article className="meta-insight-card">
                <span>CLICKS</span>
                <strong>{formatMetric(reportTotals.clicks)}</strong>
              </article>
              <article className="meta-insight-card">
                <span>OVERALL CTR</span>
                <strong>{formatMetric(reportCtr, 2)}%</strong>
              </article>
            </div>
            <div className="google-live-table-wrap">
              <table className="campaign-table google-live-table meta-insights-table">
                <thead>
                  <tr>
                    <th>Campaign</th>
                    <th>Impressions</th>
                    <th>Reach</th>
                    <th>Clicks</th>
                    <th>Spend</th>
                    <th>CPC</th>
                    <th>CTR</th>
                    <th>Frequency</th>
                  </tr>
                </thead>
                <tbody>
                  {reports.map((report) => (
                    <tr key={report.campaignId}>
                      <td>
                        <strong className="google-live-campaign-name">
                          {report.campaignName || "Untitled campaign"}
                        </strong>
                        <span className="google-campaign-id">
                          ID {report.campaignId}
                        </span>
                      </td>
                      <td>{formatMetric(report.impressions)}</td>
                      <td>{formatMetric(report.reach)}</td>
                      <td>{formatMetric(report.clicks)}</td>
                      <td>
                        {formatSpend(report.spend, selectedAccountDetails?.currency)}
                      </td>
                      <td>
                        {formatSpend(
                          report.costPerClick,
                          selectedAccountDetails?.currency
                        )}
                      </td>
                      <td>
                        {report.clickThroughRate == null
                          ? "—"
                          : `${formatMetric(report.clickThroughRate, 2)}%`}
                      </td>
                      <td>{formatMetric(report.frequency, 2)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </section>

      {showCreateForm && selectedAccount && (
        <section className="google-account-card">
          <div className="google-section-heading">
            <div>
              <span className="google-section-kicker">NEW CAMPAIGN</span>
              <h2>Create a campaign</h2>
            </div>
          </div>
          <form className="google-edit-form" onSubmit={submitCampaign}>
            <label className="form-field">
              <span>Campaign name</span>
              <input
                className="google-input"
                value={campaignForm.name}
                onChange={(event) =>
                  updateCampaignForm("name", event.target.value)
                }
                maxLength={255}
                required
              />
            </label>
            <label className="form-field">
              <span>Objective</span>
              <select
                className="google-input"
                value={campaignForm.objective}
                onChange={(event) =>
                  updateCampaignForm("objective", event.target.value)
                }
              >
                {objectives.map((objective) => (
                  <option key={objective.value} value={objective.value}>
                    {objective.label}
                  </option>
                ))}
              </select>
            </label>
            <label className="form-field">
              <span>Initial status</span>
              <input
                className="google-input"
                value="Paused"
                readOnly
                aria-describedby="meta-campaign-status-help"
              />
              <small id="meta-campaign-status-help">
                Meta requires new campaigns to be created paused. Set up an ad
                set and ad before activating the campaign.
              </small>
            </label>
            <fieldset className="form-field meta-category-fieldset">
              <legend>Special ad categories</legend>
              <p className="google-muted-copy">
                Select every category that applies. Leave unchecked if none apply.
              </p>
              <div className="meta-category-options">
                {specialAdCategories.map((category) => (
                  <label key={category.value}>
                    <input
                      type="checkbox"
                      checked={campaignForm.specialAdCategories.includes(
                        category.value
                      )}
                      onChange={() => toggleSpecialAdCategory(category.value)}
                    />
                    <span>{category.label}</span>
                  </label>
                ))}
              </div>
            </fieldset>
            <p className="google-muted-copy">
              This creates the campaign only. An ad set and ad must be created
              separately before the campaign can deliver.
            </p>
            {createCampaignError && (
              <div className="google-error" role="alert">
                {createCampaignError}
              </div>
            )}
            <div className="google-modal-actions">
              <button
                type="button"
                className="google-secondary-button"
                onClick={() => setShowCreateForm(false)}
                disabled={creatingCampaign}
              >
                Cancel
              </button>
              <button
                type="submit"
                className="google-primary-button"
                disabled={creatingCampaign}
              >
                {creatingCampaign ? "Creating..." : "Create campaign"}
              </button>
            </div>
          </form>
        </section>
      )}

      {editingCampaign && (
        <div className="google-modal-backdrop">
          <section
            className="google-edit-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="edit-meta-campaign-title"
          >
            <div className="google-section-heading">
              <div>
                <span className="google-section-kicker">
                  CAMPAIGN {editingCampaign.id}
                </span>
                <h2 id="edit-meta-campaign-title">Edit campaign</h2>
              </div>
              <button
                className="google-modal-close"
                type="button"
                onClick={closeCampaignEditor}
                disabled={savingCampaign}
                aria-label="Close edit campaign"
              >
                ×
              </button>
            </div>
            <form className="google-edit-form" onSubmit={submitCampaignUpdate}>
              <label className="form-field">
                <span>Campaign name</span>
                <input
                  className="google-input"
                  value={editCampaignName}
                  onChange={(event) => setEditCampaignName(event.target.value)}
                  maxLength={255}
                  required
                />
              </label>
              <label className="form-field">
                <span>Status</span>
                <select
                  className="google-input"
                  value={editCampaignStatus}
                  onChange={(event) => setEditCampaignStatus(event.target.value)}
                >
                  <option value="ACTIVE">Active</option>
                  <option value="PAUSED">Paused</option>
                </select>
              </label>
              {editCampaignError && (
                <div className="google-error" role="alert">
                  {editCampaignError}
                </div>
              )}
              <div className="google-modal-actions">
                <button
                  type="button"
                  className="google-secondary-button"
                  onClick={closeCampaignEditor}
                  disabled={savingCampaign}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  className="google-primary-button"
                  disabled={savingCampaign}
                >
                  {savingCampaign ? "Saving..." : "Save changes"}
                </button>
              </div>
            </form>
          </section>
        </div>
      )}
    </div>
  );
}
