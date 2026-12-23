import { useCallback, useEffect, useState } from "react";
import { getMetaAdsAccounts, getMetaAdsConnectUrl } from "../services/adService";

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

export default function MetaAds() {
  const [accounts, setAccounts] = useState([]);
  const [selectedAccount, setSelectedAccount] = useState("");
  const [connectionState, setConnectionState] = useState("loading");
  const [pageError, setPageError] = useState("");
  const [notice, setNotice] = useState(getOAuthNotice);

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

  useEffect(() => {
    if (new URLSearchParams(window.location.search).has("metaAds")) {
      window.history.replaceState({}, "", window.location.pathname);
    }
    loadAccounts();
  }, [loadAccounts]);

  const connected = connectionState === "connected";
  const selectedAccountDetails = accounts.find(
    (account) => account.id === selectedAccount
  );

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
            disabled={connectionState === "loading"}
          >
            {connectionState === "loading" ? "Checking..." : "Refresh"}
          </button>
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
          <span className="google-summary-label">SELECTED ACCOUNT</span>
          <strong>{selectedAccountDetails?.name || "—"}</strong>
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
          <div className="google-account-details">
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
            <span className="google-section-kicker">WORKSPACE</span>
            <h2>Campaigns and performance</h2>
          </div>
        </div>
        <div className="google-empty-state">
          <strong>
            {selectedAccountDetails
              ? `${selectedAccountDetails.name || "This account"} is ready`
              : "Connect and select an account"}
          </strong>
          <span>
            Campaign data and management will be available in a following step.
          </span>
        </div>
      </section>
    </div>
  );
}
