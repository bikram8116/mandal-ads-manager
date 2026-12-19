import { Link } from "react-router-dom";

export default function PlatformPreview({ platform }) {
  return (
    <div className={`meta-workspace provider-preview provider-${platform.theme}`}>
      <Link to="/" className="back-link"><span aria-hidden="true">←</span> All platforms</Link>
      <section className="meta-hero">
        <div className="meta-hero-content">
          <div className="meta-hero-mark provider-preview-mark" aria-hidden="true">
            {platform.mark}
          </div>
          <div className="meta-workspace-label">{platform.name.toUpperCase()} WORKSPACE</div>
          <h1>{platform.headline}</h1>
          <p>{platform.introduction}</p>
          <div className="integration-notice">
            <span className="notice-icon" aria-hidden="true">i</span>
            <div>
              <strong>Preview mode</strong>
              <p>{platform.name} account connection is not configured yet. You can explore the workspace UI; no account or ads will be accessed.</p>
            </div>
          </div>
          <Link to="/" className="meta-primary-button">Back to platform choices <span aria-hidden="true">↗</span></Link>
          <div className="button-caption">{platform.name} account connection will be added in a future update.</div>
        </div>
        <div className="meta-hero-art" aria-hidden="true">
          <div className="art-orbit orbit-one" />
          <div className="art-orbit orbit-two" />
          <div className="art-orbit orbit-three" />
          <div className="art-core provider-preview-core">{platform.mark}</div>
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
          {platform.workflow.map((item, index) => (
            <article className="setup-item" key={item.title}>
              <span className="setup-number">{String(index + 1).padStart(2, "0")}</span>
              <h3>{item.title}</h3>
              <p>{item.description}</p>
            </article>
          ))}
        </div>
      </section>
    </div>
  );
}
