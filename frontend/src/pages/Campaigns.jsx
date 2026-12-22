
import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getCampaigns } from "../services/adService";

export default function Campaigns() {
  const [campaigns, setCampaigns] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let isCurrent = true;
    getCampaigns()
      .then((result) => {
        if (isCurrent) {
          setCampaigns(result);
          setError("");
        }
      })
      .catch((requestError) => {
        if (isCurrent) {
          setError(
            requestError.response?.data?.detail ||
            requestError.response?.data?.title ||
            "Could not load saved campaigns. Check that the backend is running."
          );
        }
      })
      .finally(() => {
        if (isCurrent) {
          setLoading(false);
        }
      });

    return () => {
      isCurrent = false;
    };
  }, []);

  return (
    <div className="campaign-page">
      <div className="campaign-header">
        <div>
          <span className="campaign-eyebrow">WORKSPACE</span>
          <h1>Saved campaigns</h1>
          <p className="campaign-subtitle">
            Campaign drafts saved in this workspace; manage live Google Ads campaigns in Google Ads.
          </p>
        </div>
        <Link
          to="/campaigns/create"
          className="google-primary-button"
        >
          <span aria-hidden="true">+</span>
          Save campaign
        </Link>
      </div>

      <div className="campaign-table-card">
        {error && <div className="campaign-load-error" role="alert">{error}</div>}
        <table className="campaign-table">
          <thead>
            <tr>
              <th>Campaign</th>
              <th>Type</th>
              <th>Budget</th>
              <th>Status</th>
              <th>Ads</th>
            </tr>
          </thead>

          <tbody>
            {campaigns.map((campaign) => (
              <tr key={campaign.id}>
                <td className="campaign-name">{campaign.name}</td>
                <td>{campaign.advertisingChannelType}</td>
                <td>₹{(campaign.budgetMicros / 1000000).toFixed(2)}</td>
                <td>
                  <span className={`campaign-status status-${String(campaign.status).toLowerCase()}`}>
                    {campaign.status}
                  </span>
                </td>
                <td>
                  {campaign.adGroups?.reduce(
                    (total, group) => total + (group.ads?.length || 0),
                    0
                  )}
                </td>
              </tr>
            ))}
            {!loading && campaigns.length === 0 && (
              <tr>
                <td colSpan="5">
                  <div className="campaign-empty">
                    <strong>{error ? "Saved campaigns unavailable" : "No saved campaigns yet"}</strong>
                    <span>{error ? "Resolve the API error and reload this page." : "Save a campaign draft to see it here."}</span>
                  </div>
                </td>
              </tr>
            )}
          </tbody>
        </table>
        {loading && <div className="campaign-loading">Loading campaigns...</div>}
      </div>
    </div>
  );
}
