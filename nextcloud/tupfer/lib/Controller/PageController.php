<?php

declare(strict_types=1);

namespace OCA\Tupfer\Controller;

use OCA\Tupfer\AppInfo\Application;
use OCA\Tupfer\Texts;
use OCP\AppFramework\Controller;
use OCP\AppFramework\Http\Attribute\NoAdminRequired;
use OCP\AppFramework\Http\Attribute\NoCSRFRequired;
use OCP\AppFramework\Http\ContentSecurityPolicy;
use OCP\AppFramework\Http\FeaturePolicy;
use OCP\AppFramework\Http\TemplateResponse;
use OCP\IConfig;
use OCP\IRequest;
use OCP\IURLGenerator;
use OCP\L10N\IFactory;
use OCP\Util;

/** Seite der App: der Designer im iframe, darum herum die Kopfzeile von Nextcloud. */
class PageController extends Controller {
	public function __construct(
		IRequest $request,
		private IURLGenerator $urlGenerator,
		private IConfig $config,
		private IFactory $l10nFactory,
	) {
		parent::__construct(Application::APP_ID, $request);
	}

	#[NoAdminRequired]
	#[NoCSRFRequired]
	public function index(): TemplateResponse {
		Util::addScript(Application::APP_ID, 'tupfer-main');
		Util::addStyle(Application::APP_ID, 'tupfer');

		$editorUrl = $this->urlGenerator->linkToRoute('tupfer.editor.file', ['path' => 'index.html']);
		$response = new TemplateResponse(Application::APP_ID, 'main', [
			'l10n' => Texts::get($this->l10nFactory),
			'editorUrl' => $editorUrl,
			'installed' => EditorController::isInstalled(),
			// Eingetragener Immich-Server und die Weiterleitung dorthin (für „Bild aus Immich“)
			'immichUrl' => ImmichController::serverUrl($this->config),
			'immichProxy' => $this->urlGenerator->linkToRoute('tupfer.immich.get', ['path' => 'x']),
		]);

		$csp = new ContentSecurityPolicy();
		$csp->addAllowedFrameDomain('\'self\'');
		$response->setContentSecurityPolicy($csp);

		// Aufnahmen im Designer brauchen das Mikrofon
		$features = new FeaturePolicy();
		$features->addAllowedMicrophoneDomain('\'self\'');
		$features->addAllowedFullScreenDomain('\'self\'');
		$response->setFeaturePolicy($features);
		return $response;
	}
}
