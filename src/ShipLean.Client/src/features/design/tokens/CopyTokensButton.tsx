import { copyDesignText } from '../copyDesignText';
import { designTestIds } from '../testIds';

// The bar's button: copies the repository's tokens.css. Hidden on a phone.
export function CopyTokensButton({ tokensCss }: { tokensCss: string }) {
  return (
    <button
      type="button"
      className="btn touch:hidden"
      data-testid={designTestIds.copyTokens}
      onClick={() => void copyDesignText(tokensCss, 'Copied tokens.css')}
    >
      Copy tokens.css
    </button>
  );
}
