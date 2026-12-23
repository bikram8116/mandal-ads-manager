import { Link, useSearchParams } from "react-router-dom";

function MetaSymbol() {
  return (
    <svg viewBox="0 0 48 30" aria-hidden="true">
      <path d="M4 20.5C8 8.7 12.1 3.5 16.4 3.5c7.5 0 13.7 22.9 18.4 22.9 3.9 0 7.2-6.1 9.2-12.1" />
      <path d="M4 20.5c2 6 5.3 12.1 9.2 12.1 4.7 0 10.9-22.9 18.4-22.9 4.3 0 8.4 5.2 12.4 17" />
    </svg>
  );
}

const setupItems = [
  { number: "01", title: "Campaign setup", description: "Choose an objective and structure your campaign." },
  { number: "02", title: "Audience planning", description: "Shape who sees your ads across Meta apps." },
  { number: "03", title: "Creative preview", description: "Plan the images, copy, and placements for your ads." },
];

export default function MetaAds() {
  const [searchParams] = useSearchParams();
  const connectionResult = searchParams.get("metaAds");
  const connectionMessage = connectionResult === "connected"
    ? {
      title: "Meta account connected",
      description: "Your access token was securely stored. Campaign insights and controls are still in preview.",
    }
    : connectionResult === "denied"
      ? {
        title: "Connection not completed",
        description: "Meta did not grant access. You can try connecting again when you are ready.",
      }
      : {
        title: "Preview mode",
        description: "Meta account connection is not configured yet. You can explore the workspace UI; no account or ads will be accessed.",
      };

  return (
    <div className="meta-workspace">
      <Link to="/" className="back-link"><span aria-hidden="true">←</span> All platforms</Link>
      <section className="meta-hero">
        <div className="meta-hero-content">
          <div className="meta-hero-mark"><MetaSymbol /></div>
          <div className="meta-workspace-label">META ADS WORKSPACE</div>
          <h1>Make every impression count.</h1>
          <p>Plan campaigns for Facebook and Instagram, all from one clear workspace.</p>
          <div className="integration-notice">
            <span className="notice-icon" aria-hidden="true">i</span>
            <div>
              <strong>{connectionMessage.title}</strong>
              <p>{connectionMessage.description}</p>
            </div>
          </div>
          <Link to="/" className="meta-primary-button">Back to platform choices <span aria-hidden="true">↗</span></Link>
          <div className="button-caption">
            {connectionResult === "connected"
              ? "Campaign management and reporting will be added in a future update."
              : "Meta Ads account connection from this workspace will be added in a future update."}
          </div>
        </div>
        <div className="meta-hero-art" aria-hidden="true">
          <div className="art-orbit orbit-one" />
          <div className="art-orbit orbit-two" />
          <div className="art-orbit orbit-three" />
          <div className="art-core"><MetaSymbol /></div>
          <span className="art-dot dot-one" /><span className="art-dot dot-two" /><span className="art-dot dot-three" />
        </div>
      </section>

      <section className="meta-planning">
        <div className="meta-planning-heading">
          <div>
            <div className="section-eyebrow">YOUR WORKFLOW</div>
            <h2>Everything starts with a plan</h2>
          </div>
          <span className="preview-pill">WORKSPACE PREVIEW</span>
        </div>
        <div className="setup-grid">
          {setupItems.map((item) => (
            <article className="setup-item" key={item.number}>
              <span className="setup-number">{item.number}</span>
              <h3>{item.title}</h3>
              <p>{item.description}</p>
            </article>
          ))}
        </div>
      </section>
    </div>
  );
}
