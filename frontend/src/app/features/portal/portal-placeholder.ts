import { Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';

@Component({
  selector: 'app-portal-placeholder',
  templateUrl: './portal-placeholder.html',
  styleUrl: './portal-placeholder.css',
})
export class PortalPlaceholder {
  private readonly route = inject(ActivatedRoute);

  protected readonly title = this.route.snapshot.data['title'] as string;
}
