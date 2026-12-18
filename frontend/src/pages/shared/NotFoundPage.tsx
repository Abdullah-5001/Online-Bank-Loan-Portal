import { Link } from 'react-router-dom';
import { EmptyState } from '../../components/ui';

export default function NotFoundPage() {
  return (
    <div className="wrap section">
      <EmptyState title="Page not found" text="The page you are looking for does not exist or has moved." action={<Link to="/" className="btn btn-primary">Go home</Link>} />
    </div>
  );
}
