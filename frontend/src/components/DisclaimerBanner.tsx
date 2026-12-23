import { AlertTriangle } from 'lucide-react';
import { AI_DISCLAIMER } from '../utils/museum';

interface DisclaimerBannerProps {
  text?: string;
}

export function DisclaimerBanner({ text }: DisclaimerBannerProps) {
  return (
    <div className="disclaimer-bar" role="note" data-testid="ai-disclaimer">
      <AlertTriangle size={16} aria-hidden="true" />
      <span>{text || AI_DISCLAIMER}</span>
    </div>
  );
}
