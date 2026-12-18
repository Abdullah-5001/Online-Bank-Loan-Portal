import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight } from 'lucide-react';
import { productApi } from '../../api/endpoints';
import type { LoanProduct } from '../../api/types';
import { CategoryIcon } from '../../components/brand';
import { PageLoader } from '../../components/ui';
import { money, pct, tenure } from '../../lib/format';

export function ProductCard({ product: p }: { product: LoanProduct }) {
  return (
    <article className="product-card">
      <div className="product-top">
        <span className={`product-icon cat-${p.category}`}><CategoryIcon category={p.category} /></span>
        <span className="product-cat">{p.categoryLabel}</span>
      </div>
      <h3>{p.name}</h3>
      <p className="product-desc">{p.description}</p>
      <div className="product-rate">
        <strong>{pct(p.annualRate)}</strong><span>p.a.</span>
        <small>{p.kiborTenorLabel} KIBOR {pct(p.kiborRate)} + {pct(p.spread)}</small>
      </div>
      <dl className="product-facts">
        <div><dt>Amount</dt><dd>{money(p.minAmount)} – {money(p.maxAmount)}</dd></div>
        <div><dt>Tenure</dt><dd>{tenure(p.minTenureMonths)} – {tenure(p.maxTenureMonths)}</dd></div>
        <div><dt>Processing fee</dt><dd>{pct(p.processingFeePercent, 2)}</dd></div>
      </dl>
      <Link to={`/calculator?product=${p.id}`} className="product-cta">Check eligibility <ArrowRight size={16} /></Link>
    </article>
  );
}

export default function ProductsPage() {
  const [products, setProducts] = useState<LoanProduct[] | null>(null);
  useEffect(() => { productApi.list().then(setProducts).catch(() => setProducts([])); }, []);
  return (
    <section className="section">
      <div className="wrap">
        <div className="section-head">
          <div><span className="kicker">Loan products</span><h1 className="h-page">Choose the financing that fits</h1>
            <p>All products are floating-rate and priced daily: the KIBOR offer rate for the product's benchmark tenor plus a published bank spread. Your rate is fixed on the day you apply.</p></div>
        </div>
        {!products ? <PageLoader /> : <div className="product-grid">{products.map(p => <ProductCard key={p.id} product={p} />)}</div>}
      </div>
    </section>
  );
}
