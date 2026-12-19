
import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getCampaigns } from "../services/adService";

export default function Campaigns() {
  const [campaigns, setCampaigns] = useState([]);

  useEffect(() => {
    getCampaigns()
      .then(setCampaigns)
      .catch(console.error);
  }, []);

  return (
    <div className="p-6">
      <div className="mb-5 flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-bold">
          Campaigns
        </h1>
        <Link
          to="/google-ads/create"
          className="inline-flex min-h-10 items-center gap-2 rounded-lg bg-teal-700 px-4 py-2 text-sm font-semibold text-white no-underline transition-colors hover:bg-teal-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal-700"
        >
          <span aria-hidden="true">+</span>
          Create campaign
        </Link>
      </div>

      <div className="bg-white rounded-xl overflow-x-auto">
        <table className="w-full text-left">
          <thead className="bg-gray-100">
            <tr>
              <th className="p-4">Campaign</th>
              <th className="p-4">Type</th>
              <th className="p-4">Budget</th>
              <th className="p-4">Status</th>
              <th className="p-4">Ads</th>
            </tr>
          </thead>

          <tbody>
            {campaigns.map((campaign) => (
              <tr key={campaign.id} className="border-t">
                <td className="p-4">{campaign.name}</td>
                <td className="p-4">
                  {campaign.advertisingChannelType}
                </td>
                <td className="p-4">
                  ₹{(campaign.budgetMicros / 1000000).toFixed(2)}
                </td>
                <td className="p-4">
                  {campaign.status}
                </td>
                <td className="p-4">
                  {campaign.adGroups?.reduce(
                    (total, group) => total + (group.ads?.length || 0),
                    0
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
