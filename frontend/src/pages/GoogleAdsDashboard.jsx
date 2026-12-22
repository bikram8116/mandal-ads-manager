import { useCallback, useEffect, useState } from "react";
import {
  getGoogleAdsAccounts,
  getGoogleAdsCampaigns,
  getGoogleAdsConnectUrl,
  getGoogleAdsCustomerResources,
  updateGoogleAdsCampaign,
} from "../services/adService";

function getErrorMessage(error) {
  return (
    error.response?.data?.detail ||
    error.response?.data?.title ||
    (typeof error.response?.data === "string" ? error.response.data : null) ||
    "Could not reach the API. Check that the backend is running."
  );
}

function formatBudget(budgetMicros) {
  return (Number(budgetMicros) / 1_000_000).toLocaleString(undefined, {
    maximumFractionDigits: 2,
  });
}

export default function GoogleAdsDashboard() {
  const [accounts, setAccounts] = useState([]);
  const [selectedAccount, setSelectedAccount] = useState("");
  const [connectionState, setConnectionState] = useState("loading");
  const [campaigns, setCampaigns] = useState([]);
  const [campaignsLoading, setCampaignsLoading] = useState(false);
  const [campaignError, setCampaignError] = useState("");
  const [pageError, setPageError] = useState("");
  const [notice, setNotice] = useState("");
  const [reloadCampaigns, setReloadCampaigns] = useState(0);
  const [customerResources, setCustomerResources] = useState(null);
  const [resourcesLoading, setResourcesLoading] = useState(false);
  const [resourcesError, setResourcesError] = useState("");
  const [editingCampaign, setEditingCampaign] = useState(null);
  const [editName, setEditName] = useState("");
  const [editStatus, setEditStatus] = useState("PAUSED");
  const [editBudget, setEditBudget] = useState("");
  const [savingCampaign, setSavingCampaign] = useState(false);
  const [editError, setEditError] = useState("");

  const refreshAccounts = useCallback(async () => {
    setConnectionState("loading");
    setPageError("");

    try {
      const response = await getGoogleAdsAccounts();
      const nextAccounts = Array.isArray(response.accounts)
        ? response.accounts
        : [];
      setAccounts(nextAccounts);
      setSelectedAccount((current) =>
        nextAccounts.includes(current) ? current : (nextAccounts[0] ?? "")
      );
      setConnectionState("connected");
    } catch (error) {
      setAccounts([]);
      setSelectedAccount("");

      if (error.response?.status === 409) {
        setConnectionState("disconnected");
        setPageError("");
      } else {
        setConnectionState("error");
        setPageError(getErrorMessage(error));
      }
    }
  }, []);

  useEffect(() => {
    const oauthResult = new URLSearchParams(window.location.search).get(
      "googleAds"
    );
    if (oauthResult === "connected") {
      setNotice("Google Ads account connected successfully.");
      window.history.replaceState({}, "", window.location.pathname);
    } else if (oauthResult === "denied") {
      setNotice("Google Ads authorization was cancelled.");
      window.history.replaceState({}, "", window.location.pathname);
    }

    refreshAccounts();
  }, [refreshAccounts]);

  useEffect(() => {
    if (!selectedAccount) {
      setCampaigns([]);
      setCampaignsLoading(false);
      setCampaignError("");
      return undefined;
    }

    let isCurrent = true;
    setCampaignsLoading(true);
    setCampaignError("");

    getGoogleAdsCampaigns(selectedAccount)
      .then((response) => {
        if (isCurrent) {
          setCampaigns(Array.isArray(response.campaigns) ? response.campaigns : []);
        }
      })
      .catch((error) => {
        if (isCurrent) {
          setCampaigns([]);
          setCampaignError(getErrorMessage(error));
        }
      })
      .finally(() => {
        if (isCurrent) {
          setCampaignsLoading(false);
        }
      });

    return () => {
      isCurrent = false;
    };
  }, [selectedAccount, reloadCampaigns]);

  const startEditing = (campaign) => {
    setEditingCampaign(campaign);
    setEditName(campaign.name);
    setEditStatus(campaign.status);
    setEditBudget(String(Number(campaign.budgetMicros) / 1_000_000));
    setEditError("");
  };

  const closeEditor = () => {
    if (!savingCampaign) {
      setEditingCampaign(null);
      setEditError("");
    }
  };

  const submitCampaignUpdate = async (event) => {
    event.preventDefault();
    const budget = Number(editBudget);
    if (!Number.isFinite(budget) || budget <= 0) {
      setEditError("Enter a daily budget greater than zero.");
      return;
    }

    setSavingCampaign(true);
    setEditError("");
    try {
      await updateGoogleAdsCampaign(editingCampaign.id, {
        customerId: selectedAccount,
        name: editName.trim(),
        status: editStatus,
        budgetMicros: Math.round(budget * 1_000_000),
      });
      setEditingCampaign(null);
      setNotice("Campaign updated successfully.");
      setReloadCampaigns((value) => value + 1);
    } catch (error) {
      setEditError(getErrorMessage(error));
    } finally {
      setSavingCampaign(false);
    }
  };

  const loadCustomerResources = async () => {
    setResourcesLoading(true);
    setResourcesError("");
    try {
      const response = await getGoogleAdsCustomerResources();
      setCustomerResources(
        Array.isArray(response.resourceNames) ? response.resourceNames : []
      );
    } catch (error) {
      setResourcesError(getErrorMessage(error));
    } finally {
      setResourcesLoading(false);
    }
  };

  const connected = connectionState === "connected";

  return (
    <div className="google-ads-dashboard">
      <header className="campaign-header google-dashboard-header">
        <div>
          <span className="campaign-eyebrow">GOOGLE ADS · LIVE ACCOUNT</span>
          <h1>Campaigns</h1>
          <p className="campaign-subtitle">
            Connect an account to view and manage its Google Ads campaigns.
          </p>
        </div>
        <div className="google-dashboard-actions">
          <a
            className="google-primary-button"
            href={getGoogleAdsConnectUrl()}
          >
            {connected ? "Reconnect account" : "Connect Google Ads"}
          </a>
          <button
            className="google-secondary-button"
            type="button"
            onClick={refreshAccounts}
            disabled={connectionState === "loading"}
          >
            {connectionState === "loading" ? "Checking..." : "Refresh"}
          </button>
        </div>
      </header>

      {notice && (
        <div className="google-notice" role="status">
          <span>{notice}</span>
          <button type="button" onClick={() => setNotice("")} aria-label="Dismiss">
            ×
          </button>
        </div>
      )}
      {pageError && (
        <div className="google-error" role="alert">
          {pageError}
        </div>
      )}

      <section className="google-summary-grid" aria-label="Google Ads summary">
        <article className="google-summary-card">
          <span className="google-summary-label">CONNECTION</span>
          <strong className={`google-connection-state state-${connectionState}`}>
            <span className="google-connection-dot" />
            {connectionState === "loading"
              ? "Checking"
              : connectionState === "connected"
                ? "Connected"
                : connectionState === "disconnected"
                  ? "Not connected"
                  : "Unavailable"}
          </strong>
        </article>
        <article className="google-summary-card">
          <span className="google-summary-label">ACCESSIBLE ACCOUNTS</span>
          <strong>{connected ? accounts.length : "—"}</strong>
        </article>
        <article className="google-summary-card">
          <span className="google-summary-label">CAMPAIGNS IN ACCOUNT</span>
          <strong>{selectedAccount ? campaigns.length : "—"}</strong>
        </article>
      </section>

      <section className="google-account-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">ACCOUNT</span>
            <h2>Choose an account</h2>
          </div>
          {connected && accounts.length > 0 && (
            <label className="google-account-picker">
              <span className="visually-hidden">Google Ads account</span>
              <select
                className="google-input"
                value={selectedAccount}
                onChange={(event) => setSelectedAccount(event.target.value)}
              >
                {accounts.map((account) => (
                  <option key={account} value={account}>
                    {account}
                  </option>
                ))}
              </select>
            </label>
          )}
        </div>

        {connectionState === "loading" && (
          <p className="google-muted-copy">Checking the Google Ads connection…</p>
        )}
        {connectionState === "disconnected" && (
          <p className="google-muted-copy">
            Connect a Google account to load accessible customer accounts.
          </p>
        )}
        {connected && accounts.length === 0 && (
          <p className="google-muted-copy">
            Connected, but Google returned no accessible accounts.
          </p>
        )}
        {connected && accounts.length > 0 && (
          <div className="google-account-details">
            <span>
              Selected customer <strong>{selectedAccount}</strong>
            </span>
            <button
              type="button"
              className="google-text-button"
              onClick={loadCustomerResources}
              disabled={resourcesLoading}
            >
              {resourcesLoading ? "Loading resources…" : "View customer resources"}
            </button>
          </div>
        )}
        {resourcesError && (
          <p className="google-inline-error" role="alert">{resourcesError}</p>
        )}
        {customerResources && (
          <div className="google-resource-list" aria-live="polite">
            <span>Customer resources</span>
            {customerResources.length ? (
              customerResources.map((resource) => (
                <code key={resource}>{resource}</code>
              ))
            ) : (
              <span>No customer resources returned.</span>
            )}
          </div>
        )}
      </section>

      <section className="google-campaign-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">PERFORMANCE SETUP</span>
            <h2>Campaigns</h2>
          </div>
          {selectedAccount && (
            <button
              type="button"
              className="google-secondary-button"
              onClick={() => setReloadCampaigns((value) => value + 1)}
              disabled={campaignsLoading}
            >
              {campaignsLoading ? "Loading..." : "Reload campaigns"}
            </button>
          )}
        </div>

        {!selectedAccount ? (
          <div className="google-empty-state">
            <span className="google-empty-icon" aria-hidden="true">G</span>
            <strong>Connect and select an account</strong>
            <span>Your Google Ads campaigns will appear here.</span>
          </div>
        ) : campaignError ? (
          <div className="google-error google-table-message" role="alert">
            {campaignError}
          </div>
        ) : campaignsLoading ? (
          <div className="google-table-message google-muted-copy" role="status">
            Loading campaigns…
          </div>
        ) : campaigns.length === 0 ? (
          <div className="google-empty-state">
            <strong>No campaigns found</strong>
            <span>This Google Ads account has no non-removed campaigns.</span>
          </div>
        ) : (
          <div className="google-live-table-wrap">
            <table className="campaign-table google-live-table">
              <thead>
                <tr>
                  <th>Campaign</th>
                  <th>Type</th>
                  <th>Daily budget</th>
                  <th>Status</th>
                  <th><span className="visually-hidden">Actions</span></th>
                </tr>
              </thead>
              <tbody>
                {campaigns.map((campaign) => (
                  <tr key={campaign.id}>
                    <td>
                      <strong className="google-live-campaign-name">{campaign.name}</strong>
                      <span className="google-campaign-id">ID {campaign.id}</span>
                    </td>
                    <td>{campaign.advertisingChannelType.replaceAll("_", " ")}</td>
                    <td>{formatBudget(campaign.budgetMicros)} <span className="google-budget-unit">/ day</span></td>
                    <td>
                      <span className={`campaign-status status-${campaign.status.toLowerCase()}`}>
                        {campaign.status}
                      </span>
                    </td>
                    <td>
                      <button
                        type="button"
                        className="google-text-button"
                        onClick={() => startEditing(campaign)}
                      >
                        Edit
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {editingCampaign && (
        <div className="google-modal-backdrop">
          <section
            className="google-edit-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="edit-campaign-title"
          >
            <div className="google-section-heading">
              <div>
                <span className="google-section-kicker">CAMPAIGN {editingCampaign.id}</span>
                <h2 id="edit-campaign-title">Edit campaign</h2>
              </div>
              <button
                className="google-modal-close"
                type="button"
                onClick={closeEditor}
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
                  value={editName}
                  onChange={(event) => setEditName(event.target.value)}
                  maxLength={255}
                  required
                />
              </label>
              <label className="form-field">
                <span>Status</span>
                <select
                  className="google-input"
                  value={editStatus}
                  onChange={(event) => setEditStatus(event.target.value)}
                >
                  <option value="ENABLED">Enabled</option>
                  <option value="PAUSED">Paused</option>
                </select>
              </label>
              <label className="form-field">
                <span>Daily budget (account currency units)</span>
                <input
                  className="google-input"
                  type="number"
                  min="0.01"
                  step="0.01"
                  value={editBudget}
                  onChange={(event) => setEditBudget(event.target.value)}
                  required
                />
                <small>Budget changes are available only for non-shared budgets.</small>
              </label>
              {editError && (
                <div className="google-error" role="alert">{editError}</div>
              )}
              <div className="google-modal-actions">
                <button
                  type="button"
                  className="google-secondary-button"
                  onClick={closeEditor}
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
