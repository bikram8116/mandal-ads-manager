import { useCallback, useEffect, useMemo, useState } from "react";
import {
  createLinkedInAdsCampaign,
  deleteLinkedInAdsCampaign,
  disconnectLinkedInAds,
  getLinkedInAdsAccounts,
  getLinkedInAdsCampaignGroups,
  getLinkedInAdsCampaigns,
  getLinkedInAdsConnectUrl,
  updateLinkedInAdsCampaign,
} from "../services/adService";

const objectives = [
  ["BRAND_AWARENESS", "Brand awareness"],
  ["ENGAGEMENT", "Engagement"],
  ["JOB_APPLICANTS", "Job applicants"],
  ["LEAD_GENERATION", "Lead generation"],
  ["WEBSITE_CONVERSIONS", "Website conversions"],
  ["WEBSITE_VISITS", "Website visits"],
  ["VIDEO_VIEWS", "Video views"],
];

function getErrorMessage(error) {
  return (
    error.response?.data?.detail ||
    error.response?.data?.title ||
    (typeof error.response?.data === "string" ? error.response.data : null) ||
    "Could not reach the API. Check that the backend is running."
  );
}

function initialCampaignForm() {
  return {
    name: "Mandal Test Campaign 001",
    campaignGroupId: "",
    objectiveType: "WEBSITE_VISITS",
    format: "STANDARD_UPDATE",
    costType: "CPC",
    dailyBudget: "100",
    unitCost: "5",
    country: "IN",
    language: "en",
    locationUrn: "",
    associatedEntityUrn: "urn:li:organization:265250933",
    scheduleStart: toDateTimeLocal(new Date(1798761600000)),
    scheduleEnd: toDateTimeLocal(new Date(1801353600000)),
    audienceExpansionEnabled: false,
    creativeSelection: "OPTIMIZED",
    offsiteDeliveryEnabled: false,
    connectedTelevisionOnly: false,
    optimizationTargetType: "NONE",
    pacingStrategy: "LIFETIME",
    confirmNotPolitical: true,
  };
}

function toDateTimeLocal(date) {
  const localDate = new Date(date.getTime() - date.getTimezoneOffset() * 60 * 1000);
  return localDate.toISOString().slice(0, 16);
}

function getOAuthNotice() {
  const result = new URLSearchParams(window.location.search).get("linkedinAds");
  if (result === "connected") {
    return "LinkedIn Ads account connected successfully.";
  }
  if (result === "denied") {
    return "LinkedIn Ads authorization was cancelled.";
  }
  return "";
}

export default function LinkedInAds() {
  const [accounts, setAccounts] = useState([]);
  const [selectedAccount, setSelectedAccount] = useState("");
  const [connectionState, setConnectionState] = useState("loading");
  const [campaignResult, setCampaignResult] = useState(null);
  const [pageError, setPageError] = useState("");
  const [notice, setNotice] = useState(getOAuthNotice);
  const [reloadCampaigns, setReloadCampaigns] = useState(0);
  const [disconnecting, setDisconnecting] = useState(false);
  const [showCreateForm, setShowCreateForm] = useState(false);
  const [campaignForm, setCampaignForm] = useState(initialCampaignForm);
  const [creatingCampaign, setCreatingCampaign] = useState(false);
  const [createError, setCreateError] = useState("");
  const [editingCampaign, setEditingCampaign] = useState(null);
  const [editName, setEditName] = useState("");
  const [editStatus, setEditStatus] = useState("PAUSED");
  const [editBudget, setEditBudget] = useState("");
  const [editError, setEditError] = useState("");
  const [savingCampaign, setSavingCampaign] = useState(false);
  const [deletingCampaignId, setDeletingCampaignId] = useState("");

  const selectedAccountDetails = useMemo(
    () => accounts.find((account) => account.id === selectedAccount),
    [accounts, selectedAccount]
  );
  const activeCampaignGroups = useMemo(
    () => (campaignResult?.accountId === selectedAccount
      ? campaignResult.campaignGroups
      : []).filter((group) => group.status === "ACTIVE"),
    [campaignResult, selectedAccount]
  );
  const campaignResultIsCurrent =
    campaignResult?.accountId === selectedAccount &&
    campaignResult.requestId === reloadCampaigns;
  const campaigns = campaignResultIsCurrent ? campaignResult.campaigns : [];
  const dataError = campaignResultIsCurrent ? campaignResult.error : "";
  const campaignsLoading = Boolean(selectedAccount) && !campaignResultIsCurrent;

  const loadAccounts = useCallback(async () => {
    try {
      const response = await getLinkedInAdsAccounts();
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
    } catch (error) {
      setAccounts([]);
      setSelectedAccount("");
      if (error.response?.status === 409) {
        setConnectionState("disconnected");
      } else {
        setConnectionState("error");
        setPageError(getErrorMessage(error));
      }
    }
  }, []);

  const refreshAccounts = useCallback(() => {
    setConnectionState("loading");
    setPageError("");
    void loadAccounts();
  }, [loadAccounts]);

  useEffect(() => {
    if (new URLSearchParams(window.location.search).has("linkedinAds")) {
      window.history.replaceState({}, "", window.location.pathname);
    }
    void Promise.resolve().then(loadAccounts);
  }, [loadAccounts]);

  useEffect(() => {
    if (!selectedAccount) {
      return undefined;
    }

    let isCurrent = true;
    Promise.all([
      getLinkedInAdsCampaignGroups(selectedAccount),
      getLinkedInAdsCampaigns(selectedAccount),
    ])
      .then(([groupResponse, campaignResponse]) => {
        if (isCurrent) {
          setCampaignResult({
            accountId: selectedAccount,
            requestId: reloadCampaigns,
            campaignGroups: Array.isArray(groupResponse.campaignGroups)
              ? groupResponse.campaignGroups
              : [],
            campaigns: Array.isArray(campaignResponse.campaigns)
              ? campaignResponse.campaigns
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
            campaignGroups: [],
            campaigns: [],
            error: getErrorMessage(error),
          });
        }
      });

    return () => {
      isCurrent = false;
    };
  }, [selectedAccount, reloadCampaigns]);

  const handleDisconnect = async () => {
    if (!window.confirm(
      "Disconnect LinkedIn Ads? This removes the saved access token from this workspace but does not revoke LinkedIn permissions."
    )) {
      return;
    }

    setDisconnecting(true);
    setPageError("");
    try {
      await disconnectLinkedInAds();
      setAccounts([]);
      setSelectedAccount("");
      setConnectionState("disconnected");
      setNotice("LinkedIn Ads account disconnected.");
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setDisconnecting(false);
    }
  };

  const handleCreateCampaign = async (event) => {
    event.preventDefault();
    if (!selectedAccountDetails) {
      return;
    }

    const scheduleStart = Date.parse(campaignForm.scheduleStart);
    const scheduleEnd = Date.parse(campaignForm.scheduleEnd);
    if (!Number.isFinite(scheduleStart) || !Number.isFinite(scheduleEnd) ||
        scheduleEnd <= scheduleStart) {
      setCreateError("The schedule end must be later than the schedule start.");
      return;
    }

    setCreatingCampaign(true);
    setCreateError("");
    try {
      await createLinkedInAdsCampaign({
        accountId: selectedAccount,
        campaignGroupId: campaignForm.campaignGroupId,
        name: campaignForm.name.trim(),
        objectiveType: campaignForm.objectiveType,
        format: campaignForm.format,
        costType: campaignForm.costType,
        dailyBudget: Number(campaignForm.dailyBudget),
        unitCost: Number(campaignForm.unitCost),
        currencyCode: selectedAccountDetails.currency,
        country: campaignForm.country,
        language: campaignForm.language,
        locationUrn: campaignForm.locationUrn.trim(),
        associatedEntityUrn: campaignForm.associatedEntityUrn.trim(),
        scheduleStart,
        scheduleEnd,
        audienceExpansionEnabled: campaignForm.audienceExpansionEnabled,
        creativeSelection: campaignForm.creativeSelection,
        offsiteDeliveryEnabled: campaignForm.offsiteDeliveryEnabled,
        connectedTelevisionOnly: campaignForm.connectedTelevisionOnly,
        optimizationTargetType: campaignForm.optimizationTargetType,
        pacingStrategy: campaignForm.pacingStrategy,
        politicalIntent: campaignForm.confirmNotPolitical
          ? "NOT_POLITICAL"
          : "POLITICAL",
      });
      setShowCreateForm(false);
      setCampaignForm(initialCampaignForm());
      setNotice("LinkedIn campaign created in paused status.");
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setCreateError(getErrorMessage(error));
    } finally {
      setCreatingCampaign(false);
    }
  };

  const startEditing = (campaign) => {
    setEditingCampaign(campaign);
    setEditName(campaign.name);
    setEditStatus(campaign.status);
    setEditBudget(campaign.budgetAmount);
    setEditError("");
  };

  const handleUpdateCampaign = async (event) => {
    event.preventDefault();
    setSavingCampaign(true);
    setEditError("");
    try {
      const hasBudget = editBudget.trim() !== "";
      const budget = Number(editBudget);
      if (hasBudget && (!Number.isFinite(budget) || budget <= 0)) {
        setEditError("Enter a daily budget greater than zero, or leave it blank.");
        setSavingCampaign(false);
        return;
      }

      await updateLinkedInAdsCampaign(
        selectedAccount,
        editingCampaign.id,
        {
          name: editName.trim(),
          status: editStatus,
          dailyBudget: hasBudget ? budget : null,
          currencyCode: hasBudget ? selectedAccountDetails.currency : null,
        }
      );
      setEditingCampaign(null);
      setNotice("LinkedIn campaign updated.");
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setEditError(getErrorMessage(error));
    } finally {
      setSavingCampaign(false);
    }
  };

  const handleDeleteCampaign = async (campaign) => {
    if (!window.confirm(
      `Delete "${campaign.name}"? LinkedIn may restrict deletion for campaigns that have delivered.`
    )) {
      return;
    }

    setDeletingCampaignId(campaign.id);
    setPageError("");
    try {
      await deleteLinkedInAdsCampaign(selectedAccount, campaign.id);
      setNotice("LinkedIn campaign deleted.");
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setDeletingCampaignId("");
    }
  };

  const connected = connectionState === "connected";

  return (
    <div className="google-ads-dashboard linkedin-ads-dashboard">
      <header className="campaign-header google-dashboard-header">
        <div>
          <span className="campaign-eyebrow">LINKEDIN ADS · LIVE ACCOUNT</span>
          <h1>Campaigns</h1>
          <p className="campaign-subtitle">
            Connect an account to create and manage LinkedIn campaigns.
          </p>
        </div>
        <div className="google-dashboard-actions">
          <a className="google-primary-button" href={getLinkedInAdsConnectUrl()}>
            {connected ? "Reconnect account" : "Connect LinkedIn Ads"}
          </a>
          {connected && (
            <button
              className="google-secondary-button linkedin-disconnect-button"
              type="button"
              onClick={handleDisconnect}
              disabled={disconnecting}
            >
              {disconnecting ? "Disconnecting..." : "Disconnect"}
            </button>
          )}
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
          <button type="button" onClick={() => setNotice("")} aria-label="Dismiss">×</button>
        </div>
      )}
      {pageError && <div className="google-error" role="alert">{pageError}</div>}

      <section className="google-summary-grid" aria-label="LinkedIn Ads summary">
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
            <h2>Choose an ad account</h2>
          </div>
          {connected && accounts.length > 0 && (
            <label className="google-account-picker">
              <span className="visually-hidden">LinkedIn Ads account</span>
              <select
                className="google-input"
                value={selectedAccount}
                onChange={(event) => setSelectedAccount(event.target.value)}
              >
                {accounts.map((account) => (
                  <option key={account.id} value={account.id}>
                    {account.name} · {account.currency} · {account.id}
                  </option>
                ))}
              </select>
            </label>
          )}
        </div>
        {connectionState === "loading" && (
          <p className="google-muted-copy">Checking the LinkedIn Ads connection…</p>
        )}
        {connectionState === "disconnected" && (
          <p className="google-muted-copy">
            Connect LinkedIn Ads to load the ad accounts you can access.
          </p>
        )}
        {connected && accounts.length === 0 && (
          <p className="google-muted-copy">
            Connected, but LinkedIn returned no active ad accounts.
          </p>
        )}
        {selectedAccountDetails && (
          <div className="google-account-details">
            <span>
              {selectedAccountDetails.name}
              <strong>{selectedAccountDetails.currency} · {selectedAccountDetails.status}</strong>
            </span>
            <span className="linkedin-account-id">Account ID {selectedAccount}</span>
          </div>
        )}
      </section>

      <section className="google-campaign-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">CAMPAIGN MANAGEMENT</span>
            <h2>Campaigns</h2>
          </div>
          {selectedAccount && (
            <div className="google-dashboard-actions">
              <button
                type="button"
                className="google-secondary-button"
                onClick={() => setReloadCampaigns((current) => current + 1)}
                disabled={campaignsLoading}
              >
                {campaignsLoading ? "Loading..." : "Reload campaigns"}
              </button>
              <button
                type="button"
                className="google-primary-button"
                onClick={() => {
                  setCampaignForm(initialCampaignForm());
                  setCreateError("");
                  setShowCreateForm((current) => !current);
                }}
              >
                {showCreateForm ? "Cancel" : "Create campaign"}
              </button>
            </div>
          )}
        </div>

        {showCreateForm && selectedAccountDetails && (
          <form className="linkedin-create-form" onSubmit={handleCreateCampaign}>
            <h3>New LinkedIn campaign</h3>
            <p className="linkedin-paused-note">
              New campaigns are created paused and will not serve until you activate them.
            </p>
            <p className="linkedin-policy-notice">
              LinkedIn tools may not be used to discriminate based on personal characteristics such as gender, age, race, or ethnicity.{" "}
              <a href="https://www.linkedin.com/help/lms/answer/86856" target="_blank" rel="noreferrer">
                Learn more
              </a>
            </p>
            <div className="form-grid">
              <label className="form-field">
                <span>Campaign name</span>
                <input
                  className="google-input"
                  value={campaignForm.name}
                  maxLength={200}
                  required
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    name: event.target.value,
                  })}
                />
              </label>
              <label className="form-field">
                <span>Campaign group</span>
                <select
                  className="google-input"
                  value={campaignForm.campaignGroupId}
                  required
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    campaignGroupId: event.target.value,
                  })}
                >
                  <option value="">Choose an active group</option>
                  {activeCampaignGroups.map((group) => (
                    <option key={group.id} value={group.id}>{group.name}</option>
                  ))}
                </select>
              </label>
              <label className="form-field">
                <span>Campaign type</span>
                <input className="google-input" value="SPONSORED_UPDATES" readOnly />
              </label>
              <label className="form-field">
                <span>Objective</span>
                <select
                  className="google-input"
                  value={campaignForm.objectiveType}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    objectiveType: event.target.value,
                  })}
                >
                  {objectives.map(([value, label]) => (
                    <option key={value} value={value}>{label}</option>
                  ))}
                </select>
              </label>
              <label className="form-field">
                <span>Ad format</span>
                <input className="google-input" value={campaignForm.format} readOnly />
              </label>
              <label className="form-field">
                <span>Initial status</span>
                <input className="google-input" value="PAUSED" readOnly />
              </label>
              <label className="form-field">
                <span>Cost type</span>
                <select
                  className="google-input"
                  value={campaignForm.costType}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    costType: event.target.value,
                  })}
                >
                  <option value="CPC">Cost per click (CPC)</option>
                  <option value="CPM">Cost per thousand impressions (CPM)</option>
                  <option value="CPV">Cost per view (CPV)</option>
                </select>
              </label>
              <label className="form-field">
                <span>Daily budget ({selectedAccountDetails.currency})</span>
                <input
                  className="google-input"
                  type="number"
                  min="0.01"
                  step="0.01"
                  required
                  value={campaignForm.dailyBudget}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    dailyBudget: event.target.value,
                  })}
                />
              </label>
              <label className="form-field">
                <span>Unit cost ({selectedAccountDetails.currency})</span>
                <input
                  className="google-input"
                  type="number"
                  min="0"
                  step="0.01"
                  required
                  value={campaignForm.unitCost}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    unitCost: event.target.value,
                  })}
                />
              </label>
              <label className="form-field">
                <span>LinkedIn geo URN</span>
                <input
                  className="google-input"
                  placeholder="urn:li:geo:103644278"
                  required
                  value={campaignForm.locationUrn}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    locationUrn: event.target.value,
                  })}
                />
                <small>Enter a supported geo URN from LinkedIn Campaign Manager.</small>
              </label>
              <label className="form-field">
                <span>Sponsoring organization URN</span>
                <input
                  className="google-input"
                  placeholder="urn:li:organization:2414183"
                  required
                  value={campaignForm.associatedEntityUrn}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    associatedEntityUrn: event.target.value,
                  })}
                />
              </label>
              <label className="form-field">
                <span>Country code</span>
                <input
                  className="google-input"
                  autoComplete="country"
                  maxLength={2}
                  required
                  value={campaignForm.country}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    country: event.target.value.toUpperCase(),
                  })}
                />
              </label>
              <label className="form-field">
                <span>Language code</span>
                <input
                  className="google-input"
                  maxLength={2}
                  required
                  value={campaignForm.language}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    language: event.target.value.toLowerCase(),
                  })}
                />
              </label>
              <label className="form-field">
                <span>Schedule start</span>
                <input
                  className="google-input"
                  type="datetime-local"
                  required
                  value={campaignForm.scheduleStart}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    scheduleStart: event.target.value,
                  })}
                />
              </label>
              <label className="form-field">
                <span>Schedule end</span>
                <input
                  className="google-input"
                  type="datetime-local"
                  required
                  value={campaignForm.scheduleEnd}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    scheduleEnd: event.target.value,
                  })}
                />
              </label>
              <label className="form-field">
                <span>Creative selection</span>
                <select
                  className="google-input"
                  value={campaignForm.creativeSelection}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    creativeSelection: event.target.value,
                  })}
                >
                  <option value="OPTIMIZED">Optimized</option>
                  <option value="ROTATE">Rotate evenly</option>
                </select>
              </label>
              <label className="form-field">
                <span>Optimization target</span>
                <input
                  className="google-input"
                  value={campaignForm.optimizationTargetType}
                  readOnly
                />
              </label>
              <label className="form-field">
                <span>Pacing strategy</span>
                <select
                  className="google-input"
                  value={campaignForm.pacingStrategy}
                  onChange={(event) => setCampaignForm({
                    ...campaignForm,
                    pacingStrategy: event.target.value,
                  })}
                >
                  <option value="LIFETIME">Lifetime</option>
                  <option value="DAILY">Daily</option>
                </select>
              </label>
            </div>
            <div className="linkedin-campaign-options">
              {[
                ["audienceExpansionEnabled", "Enable audience expansion"],
                ["offsiteDeliveryEnabled", "Enable offsite delivery"],
                ["connectedTelevisionOnly", "Connected TV only"],
              ].map(([key, label]) => (
                <label key={key}>
                  <input
                    type="checkbox"
                    checked={campaignForm[key]}
                    onChange={(event) => setCampaignForm({
                      ...campaignForm,
                      [key]: event.target.checked,
                    })}
                  />
                  <span>{label}</span>
                </label>
              ))}
            </div>
            <label className="linkedin-political-confirm">
              <input
                type="checkbox"
                checked={campaignForm.confirmNotPolitical}
                onChange={(event) => setCampaignForm({
                  ...campaignForm,
                  confirmNotPolitical: event.target.checked,
                })}
              />
              <span>
                I confirm this is not political advertising. None of my ads qualify as political advertising under the laws of the targeted countries, including EU law.
              </span>
            </label>
            {activeCampaignGroups.length === 0 && (
              <div className="google-inline-error" role="alert">
                This account has no active campaign groups. Create or activate a group in LinkedIn Campaign Manager first.
              </div>
            )}
            {createError && <div className="google-inline-error" role="alert">{createError}</div>}
            <div className="google-modal-actions">
              <button
                className="google-secondary-button"
                type="button"
                onClick={() => setShowCreateForm(false)}
                disabled={creatingCampaign}
              >
                Cancel
              </button>
              <button
                className="google-primary-button"
                type="submit"
                disabled={creatingCampaign || activeCampaignGroups.length === 0}
              >
                {creatingCampaign ? "Creating..." : "Create paused campaign"}
              </button>
            </div>
          </form>
        )}

        {!selectedAccount ? (
          <div className="google-empty-state">
            <span className="google-empty-icon linkedin-empty-icon" aria-hidden="true">in</span>
            <strong>Connect and select an account</strong>
            <span>Your LinkedIn Ads campaigns will appear here.</span>
          </div>
        ) : dataError ? (
          <div className="google-error google-table-message" role="alert">{dataError}</div>
        ) : campaignsLoading ? (
          <div className="google-table-message google-muted-copy" role="status">
            Loading LinkedIn campaigns…
          </div>
        ) : campaigns.length === 0 ? (
          <div className="google-empty-state">
            <strong>No campaigns found</strong>
            <span>Create a paused campaign to start setting up your LinkedIn Ads.</span>
          </div>
        ) : (
          <div className="google-live-table-wrap">
            <table className="campaign-table google-live-table">
              <thead>
                <tr>
                  <th>Campaign</th>
                  <th>Objective</th>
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
                    <td>{campaign.objectiveType.replaceAll("_", " ") || "—"}</td>
                    <td>
                      {campaign.budgetAmount
                        ? `${campaign.currencyCode} ${campaign.budgetAmount} / day`
                        : "—"}
                    </td>
                    <td>
                      <span className={`campaign-status status-${campaign.status.toLowerCase()}`}>
                        {campaign.status}
                      </span>
                    </td>
                    <td className="linkedin-campaign-actions">
                      <button
                        type="button"
                        className="google-text-button"
                        onClick={() => startEditing(campaign)}
                      >
                        Edit
                      </button>
                      <button
                        type="button"
                        className="google-text-button meta-delete-button"
                        onClick={() => handleDeleteCampaign(campaign)}
                        disabled={deletingCampaignId === campaign.id}
                      >
                        {deletingCampaignId === campaign.id ? "Deleting..." : "Delete"}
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
          <section className="google-edit-modal" aria-labelledby="linkedin-edit-title">
            <div className="google-section-heading">
              <div>
                <span className="google-section-kicker">LINKEDIN ADS</span>
                <h2 id="linkedin-edit-title">Edit campaign</h2>
              </div>
              <button
                type="button"
                className="google-modal-close"
                onClick={() => setEditingCampaign(null)}
                aria-label="Close editor"
                disabled={savingCampaign}
              >
                ×
              </button>
            </div>
            <form className="google-edit-form" onSubmit={handleUpdateCampaign}>
              <label className="form-field">
                <span>Campaign name</span>
                <input
                  className="google-input"
                  value={editName}
                  maxLength={200}
                  required
                  onChange={(event) => setEditName(event.target.value)}
                />
              </label>
              <label className="form-field">
                <span>Status</span>
                <select
                  className="google-input"
                  value={editStatus}
                  onChange={(event) => setEditStatus(event.target.value)}
                >
                  <option value="PAUSED">Paused</option>
                  <option value="ACTIVE">Active — campaign may serve</option>
                  <option value="ARCHIVED">Archived</option>
                </select>
              </label>
              <label className="form-field">
                <span>Daily budget ({selectedAccountDetails?.currency})</span>
                <input
                  className="google-input"
                  type="number"
                  min="0.01"
                  step="0.01"
                  value={editBudget}
                  onChange={(event) => setEditBudget(event.target.value)}
                />
                <small>Leave blank to keep the existing budget unchanged.</small>
              </label>
              {editError && <div className="google-inline-error" role="alert">{editError}</div>}
              <div className="google-modal-actions">
                <button
                  className="google-secondary-button"
                  type="button"
                  onClick={() => setEditingCampaign(null)}
                  disabled={savingCampaign}
                >
                  Cancel
                </button>
                <button className="google-primary-button" type="submit" disabled={savingCampaign}>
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
