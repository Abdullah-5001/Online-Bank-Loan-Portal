import { useSearchParams } from 'react-router-dom';
import { EligibilityCalculator } from '../../components/EligibilityCalculator';

export default function CalculatorPage() {
  const [params] = useSearchParams();
  return (
    <section className="section">
      <div className="wrap">
        <div className="section-head">
          <div><span className="kicker">Eligibility calculator</span><h1 className="h-page">How much can you borrow?</h1>
            <p>Your estimate uses today's KIBOR, the product spread and our debt-burden policy. Nothing is saved and no credit check is performed.</p></div>
        </div>
        <EligibilityCalculator initialProductId={params.get('product') ?? undefined} />
      </div>
    </section>
  );
}
