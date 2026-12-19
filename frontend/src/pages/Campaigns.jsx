
import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getCampaigns } from "../services/adService";

export default function Campaigns() {
  const [campaigns, setCampaigns] = useState([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    getCampaigns()
      .then(setCampaigns)
      .catch(console.error)
      .finally(() => setLoading(false));
  }, []);

  return (
    <div className="campaign-page">
      <div className="campaign-header">
        <div>
          <span className="campaign-eyebrow">GOOGLE ADS</span>
          <h1>Campaigns</h1>
        </div>
        <Link
          to="/google-ads/create"
          className="google-primary-button"
        >
          <span aria-hidden="true">+</span>
          Create campaign
        </Link>
      </div>

      <div className="campaign-table-card">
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
                    <strong>No campaigns yet</strong>
                    <span>Create a campaign to start advertising on Google.</span>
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
