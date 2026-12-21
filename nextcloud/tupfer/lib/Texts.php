<?php

declare(strict_types=1);

namespace OCA\Tupfer;

use OCA\Tupfer\AppInfo\Application;
use OCP\IL10N;
use OCP\L10N\IFactory;

/**
 * Übersetzungen der App (l10n/*.json, der deutsche Text ist der Schlüssel). Maßgeblich sind wie in tupfer-files.js
 * die ersten zwei Buchstaben der Sprache von Nextcloud (de_DE → de, pt_BR → pt); andere Sprachen zeigen Deutsch.
 */
class Texts {
	public static function get(IFactory $factory): IL10N {
		$language = strtolower(substr($factory->findLanguage(), 0, 2));
		return $factory->get(Application::APP_ID, $factory->languageExists(Application::APP_ID, $language) ? $language : 'de');
	}
}
